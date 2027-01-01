// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file: the body's hit shapes (Shape, Shapes), skin lookups (NearestSkin, SkinPoints, SkinTriangles, Vertices,
// Normals), placing a wound (Add, Land, Draw, Uniforms, TellWound), adding over several frames (AddSoon, AddNow,
// AddTimed, OnItsWay), and an arm torn off / a stump capped (ArmTorn, Stump).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GillaWounds
{
	// ---- shapes ---------------------------------------------------------------------------------------------

	// The body part nearest to a world point: a capsule each for the head, the middle and each arm's upper arm and
	// forearm (as far as they're still on). False when there's no ape skeleton here.
	private bool Shape(Vector3 at, float reach, out GoreSection section, out string on, out Vector3 surface, out Vector3 normal, out float best, List<(GoreSection section, string bone)> all = null)
	{
		Find();
		section = GoreSection.Torso;
		on = null;
		surface = at;
		normal = Vector3.up;
		best = reach;
		if (!bones.ContainsKey("head") || !bones.ContainsKey("spine") || !bones.ContainsKey("upperarm_L") || !bones.ContainsKey("upperarm_R"))
		{
			return false;
		}
		float size = bones["spine"].bone.lossyScale.x;
		float nearestD = reach;
		GoreSection nearestSection = section;
		string nearestBone = null;
		Vector3 nearestWay = normal;
		Vector3 nearestAt = at;

		// <Shape>g__Try: how far the point is outside one capsule; nearer than reach, it's listed in all; nearest so
		// far, it's the answer.
		void Try(GoreSection s, string bone, Vector3 a, Vector3 b, float radius)
		{
			Vector3 near;
			float d = ToSegment(at, a, b, out near) - size * radius;
			if (all != null && d < reach)
			{
				all.Add((s, bone));
			}
			if (d >= nearestD)
			{
				return;
			}
			nearestD = d;
			nearestSection = s;
			nearestBone = bone;
			Vector3 off = at - near;
			Vector3 way = off.sqrMagnitude > 1e-10f ? off.normalized : Vector3.up;
			nearestWay = way;
			nearestAt = near + way * (size * radius);
		}

		if (!Off(ApePart.Head))
		{
			Try(GoreSection.Head, "head", World("head", new Vector3(0f, -0.04f, 0.345f)), World("head", new Vector3(0f, -0.02f, 0.37f)), 0.082f);
		}
		Try(GoreSection.Torso, "spine", World("spine", new Vector3(0f, 0.004f, 0.075f)), World("spine", new Vector3(0f, 0.004f, 0.205f)), 0.078f);
		(ApePart part, GoreSection section, string side)[] arms = new (ApePart, GoreSection, string)[2]
		{
			(ApePart.ArmL, GoreSection.ArmL, "_L"),
			(ApePart.ArmR, GoreSection.ArmR, "_R")
		};
		for (int i = 0; i < arms.Length; i++)
		{
			(ApePart part, GoreSection sec, string side) = arms[i];
			if (Off(part))
			{
				continue;
			}
			if (!bones.ContainsKey("lowerarm" + side) || !bones.ContainsKey("hand" + side) || !bones.ContainsKey("upperarm" + side))
			{
				continue;
			}
			Transform upper = bones["upperarm" + side].bone;
			Transform lower = bones["lowerarm" + side].bone;
			Transform hand = bones["hand" + side].bone;
			Try(sec, "upperarm" + side, upper.position, lower.position, 0.04f);
			Try(sec, "lowerarm" + side, lower.position, hand.position, 0.034f);
		}
		section = nearestSection;
		on = nearestBone;
		surface = nearestAt;
		normal = nearestWay;
		best = nearestD;
		return on != null;
	}

	// Every capsule the body is hit on (world): the head (unless it's off), the middle, and each arm's upper arm,
	// forearm and hand, as far as they're left (AddLimb cuts a sawn stump short).
	public void Shapes(List<(GoreSection section, Vector3 a, Vector3 b, float radius)> into)
	{
		if (into == null)
		{
			return;
		}
		into.Clear();
		Find();
		if (!bones.ContainsKey("head") || !bones.ContainsKey("spine") || !bones.ContainsKey("upperarm_L") || !bones.ContainsKey("upperarm_R"))
		{
			return;
		}
		float size = bones["spine"].bone.lossyScale.x;
		if (!Off(ApePart.Head) && !SawnOff(ApePart.Head))
		{
			into.Add((GoreSection.Head, World("head", new Vector3(0f, -0.04f, 0.345f)), World("head", new Vector3(0f, -0.02f, 0.37f)), size * 0.082f));
		}
		into.Add((GoreSection.Torso, World("spine", new Vector3(0f, 0.004f, 0.075f)), World("spine", new Vector3(0f, 0.004f, 0.205f)), size * 0.078f));
		(ApePart part, GoreSection section, string side)[] arms = new (ApePart, GoreSection, string)[2]
		{
			(ApePart.ArmL, GoreSection.ArmL, "_L"),
			(ApePart.ArmR, GoreSection.ArmR, "_R")
		};
		float upperR = size * 0.04f;
		float lowerR = size * 0.034f;
		float handR = size * 0.03f;
		for (int i = 0; i < arms.Length; i++)
		{
			(ApePart part, GoreSection sec, string side) = arms[i];
			Dismemberment.Part p = null;
			if (copy != null)
			{
				p = copy.Find(part);
			}
			// A sawn stump still counts (as far as it's left): on a copy, while its sawn piece is still shown; with
			// no copy, while the part isn't off.
			bool stumpLeft = false;
			if (Stump(part))
			{
				if (copy != null)
				{
					stumpLeft = p != null && p.sawn && p.renderer != null && p.renderer.enabled;
				}
				else
				{
					stumpLeft = !Off(part);
				}
			}
			if (!stumpLeft && (Off(part) || SawnOff(part)))
			{
				continue;
			}
			if (!bones.ContainsKey("lowerarm" + side) || !bones.ContainsKey("hand" + side))
			{
				continue;
			}
			Transform upper = bones["upperarm" + side].bone;
			Transform lower = bones["lowerarm" + side].bone;
			Transform hand = bones["hand" + side].bone;
			AddLimb(into, part, sec, "upperarm" + side, upper.position, lower.position, upperR);
			AddLimb(into, part, sec, "lowerarm" + side, lower.position, hand.position, lowerR);
			AddLimb(into, part, sec, "hand" + side, hand.position, HandTip(side), handR);
		}
	}

	// The skin name ending of a section's part (a table for Head/Torso/ArmL; ArmR for everything else).
	private static string PartName(GoreSection section)
	{
		switch (section)
		{
			case GoreSection.Head: return "Head";
			case GoreSection.Torso: return "Torso";
			case GoreSection.ArmL: return "ArmL";
			default: return "ArmR";
		}
	}

	// The skin point (bind pose, body space) nearest to a point on a section: a fitted monster's own section's
	// points, and any skin whose name ends in the part's name.
	public Vector3 NearestSkin(GoreSection section, Vector3 point)
	{
		string name = PartName(section);
		Vector3 result = point;
		float nearest = float.MaxValue;
		if (fitted != null)
		{
			Vector3[] verts = Vertices(fittedMesh);
			byte[] sectionOf = fitted.sectionOf;
			int[] points = SkinPoints(fittedMesh, null);
			for (int i = 0; i < points.Length; i++)
			{
				int v = points[i];
				if (sectionOf[v] != (byte)section)
				{
					continue;
				}
				float d = (verts[v] - point).sqrMagnitude;
				if (d < nearest)
				{
					nearest = d;
					result = verts[v];
				}
			}
		}
		for (int s = 0; s < skins.Length; s++)
		{
			SkinnedMeshRenderer skin = skins[s];
			if (skin == null || skin.sharedMesh == null || !skin.name.EndsWith(name))
			{
				continue;
			}
			Vector3[] verts = Vertices(skin.sharedMesh);
			int[] points = SkinPoints(skin.sharedMesh, skin.sharedMaterials);
			for (int i = 0; i < points.Length; i++)
			{
				Vector3 p = verts[points[i]];
				float d = (p - point).sqrMagnitude;
				if (d < nearest)
				{
					nearest = d;
					result = p;
				}
			}
		}
		return result;
	}

	// ---- mesh caches ----------------------------------------------------------------------------------------

	// The points of a mesh's skin: those of every sub-mesh that isn't eye, flesh or bone (cached per mesh). An
	// unreadable mesh has none.
	private static int[] SkinPoints(Mesh m, Material[] mats)
	{
		int[] found;
		if (skinPoints.TryGetValue(m, out found))
		{
			return found;
		}
		if (!m.isReadable)
		{
			skinPoints[m] = Array.Empty<int>();
			return Array.Empty<int>();
		}
		HashSet<int> set = new HashSet<int>();
		for (int i = 0; i < m.subMeshCount; i++)
		{
			if (i >= mats.Length)
			{
				break;
			}
			string matName = mats[i] != null ? mats[i].name : "";
			if (matName.Contains("Eye") || matName.Contains("Flesh") || matName.Contains("Bone"))
			{
				continue;
			}
			int[] tris = m.GetTriangles(i);
			for (int t = 0; t < tris.Length; t++)
			{
				set.Add(tris[t]);
			}
		}
		found = new int[set.Count];
		set.CopyTo(found);
		skinPoints[m] = found;
		return found;
	}

	// The triangles of a mesh's skin (as SkinPoints picks its sub-meshes), cached per mesh.
	private static int[] SkinTriangles(Mesh m, Material[] mats)
	{
		int[] found;
		if (skinTriangles.TryGetValue(m, out found))
		{
			return found;
		}
		if (!m.isReadable)
		{
			skinTriangles[m] = Array.Empty<int>();
			return Array.Empty<int>();
		}
		List<int> list = new List<int>();
		for (int i = 0; i < m.subMeshCount; i++)
		{
			if (i >= mats.Length)
			{
				break;
			}
			string matName = mats[i] != null ? mats[i].name : "";
			if (matName.Contains("Eye") || matName.Contains("Flesh") || matName.Contains("Bone"))
			{
				continue;
			}
			list.AddRange(m.GetTriangles(i));
		}
		found = list.ToArray();
		skinTriangles[m] = found;
		return found;
	}

	private static Vector3[] Vertices(Mesh m)
	{
		Vector3[] v;
		if (vertices.TryGetValue(m, out v))
		{
			return v;
		}
		if (!m.isReadable)
		{
			return Array.Empty<Vector3>();
		}
		v = m.vertices;
		vertices[m] = v;
		return v;
	}

	private static Vector3[] Normals(Mesh m)
	{
		Vector3[] v;
		if (normals.TryGetValue(m, out v))
		{
			return v;
		}
		if (!m.isReadable)
		{
			return Array.Empty<Vector3>();
		}
		v = m.normals;
		normals[m] = v;
		return v;
	}

	// A wound's usual radius and depth (times its radius) per section.
	private static float RadiusOf(GoreSection s)
	{
		if (s > GoreSection.Torso)
		{
			return 0.024f;
		}
		return s == GoreSection.Head ? 0.032f : 0.035f;
	}

	private static float LengthOf(GoreSection s)
	{
		if (s > GoreSection.Torso)
		{
			return 1.6f;
		}
		return s == GoreSection.Head ? 2f : 2.2f;
	}

	// ---- placing a wound ------------------------------------------------------------------------------------

	public void Add(GoreSection section, Vector3 point, float radius = -1f)
	{
		Add(section, point, radius, Vector3.zero, -1f);
	}

	// A wound at once: placed (Land), the bones under it broken, its crater walled, and drawn on the skin.
	private void Add(GoreSection section, Vector3 point, float radius, Vector3 inward, float reach)
	{
		using (AddMark.Auto())
		{
			Had(section, point);
			int wound = Land(section, point, ref radius, inward, reach);
			if (wound < 0)
			{
				return;
			}
			foreach (Soon s in soons)
			{
				if (s.at == wound)
				{
					s.gone = true;
				}
			}
			using (BonesMark.Auto())
			{
				ShowInside(section);
				BreakBones(wound);
			}
			if (radius > 0.001f)
			{
				using (CraterMark.Auto())
				{
					Wall(wound, section);
				}
			}
			Draw(wound, wounds[wound], axes[wound], sides[wound]);
			Uniforms();
			KnockOutEyes(section, wound);
		}
	}

	// Where a wound goes: its slot (a near one grows instead), its middle a little in from the point, its radius and
	// depth (random per point, fitted to the limb or body), and a random side. -1 when the part's gone.
	// inwardGiven: the way in, if the caller knows it (else the skin's); reach: how deep it may go at most.
	private int Land(GoreSection section, Vector3 point, ref float radius, Vector3 inwardGiven = default(Vector3), float reach = -1f)
	{
		using (LandMark.Auto())
		{
			Find();
			if (section == GoreSection.Head && Headless)
			{
				return -1;
			}
			if (Gone(section))
			{
				return -1;
			}
			Open();
			int rx = (int)Math.Round(point.x * 9000f);
			int ry = (int)Math.Round(point.y * 9000f);
			int rz = (int)Math.Round(point.z * 9000f);
			System.Random rng = new System.Random(rx * 397 + ry * 619 + rz * 1021);
			// <Land>g__R
			float R()
			{
				return (float)rng.NextDouble();
			}
			if (radius <= 0f)
			{
				radius = RadiusOf(section) * (Mathf.Clamp01(R()) * 0.4200001f + 0.78f);
			}
			float length = LengthOf(section) * (Mathf.Clamp01(R()) * 0.35f + 0.8f);
			Vector3 inward = inwardGiven.sqrMagnitude > 0.5f ? inwardGiven.normalized : Inward(section, point);
			if (radius > 0.001f && fitted != null)
			{
				FitToLimb(section, point, ref radius, ref length);
			}
			else if (radius > 0.001f && section > GoreSection.Torso)
			{
				FitToBody(point, inward, ref radius, ref length);
			}
			if (reach > 0f && radius > 0.001f)
			{
				// RECOVERY: unsure — the multiplier sits in an outlined code piece the dump doesn't show; 1.12 is the
				// one the same depth math uses everywhere else here (FitToLimb, the merge below)
				length = Mathf.Max(Mathf.Min(length, reach / (radius * 1.12f)), 0.6f);
			}
			Vector3 at = point + inward * (radius * length * 0.12f);
			for (int i = 0; i < count; i++)
			{
				if (sides[i].w < 0f)
				{
					continue;
				}
				Vector4 w = wounds[i];
				if (Vector3.Distance(new Vector3(w.x, w.y, w.z), at) < w.w * 0.7f)
				{
					// near enough an earlier one: that one grows
					float grown = Mathf.Min(w.w * 1.25f, radius * 1.8f);
					wounds[i].w = grown;
					if (reach > 0f)
					{
						float deep = Mathf.Max(w.w * axes[i].w * 1.12f, reach);
						axes[i].w = Mathf.Max(Mathf.Min(axes[i].w, deep / (grown * 1.12f)), 0.6f);
					}
					return i;
				}
			}
			int slot;
			if (fitted != null)
			{
				slot = FreeSlot();
				if (slot < 0)
				{
					// no slot free: the nearest one grows
					int nearest = 0;
					for (int i = 1; i < count; i++)
					{
						Vector3 a = new Vector3(wounds[i].x, wounds[i].y, wounds[i].z) - at;
						Vector3 b = new Vector3(wounds[nearest].x, wounds[nearest].y, wounds[nearest].z) - at;
						if (a.sqrMagnitude < b.sqrMagnitude)
						{
							nearest = i;
						}
					}
					wounds[nearest].w = Mathf.Min(wounds[nearest].w * 1.2f, radius + radius);
					return nearest;
				}
				landedOn[slot] = section;
				stumps[slot] = false;
			}
			else
			{
				if (count < 6)
				{
					slot = count;
					count++;
				}
				else
				{
					slot = next;
				}
				next = (next + 1) % 6;
			}
			wounds[slot] = new Vector4(at.x, at.y, at.z, radius);
			axes[slot] = new Vector4(inward.x, inward.y, inward.z, length);
			float d1 = R();
			float d2 = R();
			float d3 = R();
			Vector3 side = Vector3.Cross(inward, new Vector3(d1 - 0.5f, d2 - 0.5f, d3 - 0.5f)).normalized;
			float turn = R() * 3.1415927f;
			sides[slot] = new Vector4(side.x, side.y, side.z, turn + turn);
			return slot;
		}
	}

	private void Draw(int at, Vector4 wound, Vector4 axis, Vector4 side)
	{
		drawnOn[at] = true;
		drawn[at] = wound;
		drawnAxes[at] = axis;
		drawnSides[at] = side;
	}

	// Every skin material gets the wounds drawn so far.
	private void Uniforms()
	{
		foreach (Material m in skinMats)
		{
			for (int i = 0; i < 6; i++)
			{
				TellWound(m, i, drawnOn[i], drawn[i], drawnAxes[i], drawnSides[i]);
			}
		}
	}

	// One wound slot on a material: its middle and radius, its way in and depth, its side, and its three spots
	// (off: zero, straight in, no side).
	private static void TellWound(Material m, int i, bool on, Vector4 wound, Vector4 axis, Vector4 side)
	{
		m.SetVector(WoundIds[i], on ? wound : Vector4.zero);
		m.SetVector(AxisIds[i], on ? axis : new Vector4(0f, 0f, 1f, 1f));
		m.SetVector(SideIds[i], on ? side : new Vector4(1f, 0f, 0f, 0f));
		for (int j = 0; j < 3; j++)
		{
			m.SetVector(SpotIds[i * 3 + j], on ? Spot(wound, axis, side, j) : Vector4.zero);
		}
	}

	// ---- over several frames --------------------------------------------------------------------------------

	public void AddSoon(GoreSection section, Vector3 point, bool burst = false)
	{
		AddSoon(section, point, -1f, burst);
	}

	// A wound that may wait: with no kill cam it's added at once (and bursts); otherwise it's added now while this
	// frame's budget lasts and nothing waits before it, else it waits its turn.
	public void AddSoon(GoreSection section, Vector3 point, float radius, bool burst)
	{
		Had(section, point);
		if (KillCam.Local == null)
		{
			Add(section, point, radius);
			if (burst)
			{
				Burst(section, point);
			}
			return;
		}
		if (!AddedEnough && (waiting.Count < 1 || adding))
		{
			AddNow(section, point, radius, burst);
			return;
		}
		waiting.Enqueue((this, section, point, radius, burst));
		if (!busy.Contains(this))
		{
			busy.Add(this);
		}
	}

	// Adds one now, timing it against this frame's budget.
	private void AddNow(GoreSection section, Vector3 point, float radius, bool burst)
	{
		if (addFrame != Time.frameCount)
		{
			addFrame = Time.frameCount;
			addFor.Restart();
		}
		else
		{
			addFor.Start();
		}
		AddTimed(section, point, radius, burst);
		addFor.Stop();
	}

	// Places it now; the rest (crater, drawing) comes over the next frames.
	private void AddTimed(GoreSection section, Vector3 point, float radius, bool burst)
	{
		using (AddMark.Auto())
		{
			float r = radius;
			int at = Land(section, point, ref r, Vector3.zero, -1f);
			if (at < 0)
			{
				return;
			}
			foreach (Soon s in soons)
			{
				if (s.at == at)
				{
					s.gone = true;
				}
			}
			Soon soon = new Soon();
			soon.at = at;
			soon.section = section;
			soon.burst = burst;
			soon.point = point;
			OnItsWay(soon, r);
		}
	}

	// A placed wound on its way: its insides shown and marked now, its crater made on a worker thread.
	private void OnItsWay(Soon s, float radius)
	{
		int at = s.at;
		serials++;
		s.serial = serials;
		s.wound = wounds[at];
		s.axis = axes[at];
		s.side = sides[at];
		using (MarkMark.Auto())
		{
			ShowInside(s.section);
			Mark(at);
		}
		if (radius > 0.001f)
		{
			using (PrepMark.Auto())
			{
				s.crater = Prep(at, s.section);
			}
			CraterIn c = s.crater;
			if (c != null)
			{
				s.made = GillaThreads.Run(() => Crater(c));
			}
		}
		soons.Add(s);
		if (!busy.Contains(this))
		{
			busy.Add(this);
		}
	}

	// A fitted body's free wound slot (a spent one, or the next new one); -1 when all six are in use.
	private int FreeSlot()
	{
		int n = count;
		for (int i = 0; i < n; i++)
		{
			if (wounds[i].w <= 0f)
			{
				return i;
			}
		}
		if (n > 5)
		{
			return -1;
		}
		count = n + 1;
		return n;
	}

	// On a fitted monster: no wider than three quarters of its limb, no deeper than across it.
	private void FitToLimb(GoreSection section, Vector3 point, ref float radius, ref float length)
	{
		MonsterGore.Limb limb = LimbNear(section, point);
		if (limb == null)
		{
			return;
		}
		radius = Mathf.Max(Mathf.Min(radius, limb.radius * 0.75f), 0.006f);
		float most = (limb.radius + limb.radius) * 0.65f / (radius * 1.12f);
		length = Mathf.Max(Mathf.Min(length, most), 0.6f);
	}

	private MonsterGore.Limb LimbNear(GoreSection section, Vector3 point)
	{
		MonsterGore.Limb[] limbs = fitted.limbs;
		MonsterGore.Limb best = null;
		float bestD = float.MaxValue;
		for (int i = 0; i < limbs.Length; i++)
		{
			MonsterGore.Limb limb = limbs[i];
			if (limb.section != section)
			{
				continue;
			}
			Vector3 near;
			float d = ToSegment(point, limb.from, limb.to, out near);
			if (d < bestD)
			{
				bestD = d;
				best = limb;
			}
		}
		return best;
	}

	// ---- parts off ------------------------------------------------------------------------------------------

	// An arm's come off at a cut (body space; way points out to the piece): wounds past the cut go with it, broken
	// bones in the upper arm are cut there, the rest of its bones and blood go with the piece.
	public void ArmTorn(GoreSection section, Vector3 cut, Vector3 way, GameObject piece)
	{
		Find();
		Open();
		armOff[(int)section] = true;
		cuts[(int)section] = new Vector4(way.x, way.y, way.z, Vector3.Dot(cut, way));
		string side = section == GoreSection.ArmL ? "_L" : "_R";
		(Transform bone, Matrix4x4 bind) upper;
		bones.TryGetValue("upperarm" + side, out upper);
		for (int i = 0; i < count; i++)
		{
			Vector4 w = wounds[i];
			if (w.w <= 0f || landedOn[i] != section)
			{
				continue;
			}
			Vector3 at = new Vector3(w.x, w.y, w.z);
			if (Vector3.Dot(at - cut, way) <= -(w.w * axes[i].w))
			{
				continue;
			}
			wounds[i].w = 0f;
			drawnOn[i] = false;
			GameObject wall = walls[i];
			walls[i] = null;
			if (wall == null)
			{
				continue;
			}
			GillaWoundBend bend;
			if (wall.TryGetComponent<GillaWoundBend>(out bend) && bend.other != null)
			{
				bend.other = null;
				bend.Bend();
			}
			pieces.RemoveAll(x => x.go == wall);
			Off(wall, piece);
		}
		for (int i = breakable.Count - 1; i >= 0; i--)
		{
			Broken b = breakable[i];
			if (b.filter == null || b.section != section)
			{
				continue;
			}
			if (upper.bone != null && b.filter.transform.parent == upper.bone)
			{
				b.cut = new Vector4(way.x, way.y, way.z, Vector3.Dot(cut, way));
				if (KillCam.Local == null)
				{
					if (b.left != null)
					{
						Break(b);
					}
				}
				else if (b.left != null)
				{
					toBreak.Add(b);
				}
				continue;
			}
			GameObject go = b.filter.gameObject;
			pieces.RemoveAll(x => x.go == go);
			breakable.RemoveAt(i);
			Off(go, piece);
		}
		(Transform bone, Matrix4x4 bind) lower;
		if (bones.TryGetValue("lowerarm" + side, out lower) && lower.bone != null)
		{
			Transform[] all = lower.bone.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < all.Length; i++)
			{
				if (all[i].name == "WoundBlood")
				{
					Off(all[i].gameObject, piece);
				}
			}
		}
		if (toBreak.Count > 0 && !busy.Contains(this))
		{
			busy.Add(this);
		}
		Uniforms();
		foreach (Material m in skinMats)
		{
			m.SetFloat(section == GoreSection.ArmL ? OffLId : OffRId, 1f);
		}
	}

	// The cap of a cut part: a wound slot at the cut, as wide as the cut and a little in (body space).
	public void Stump(GoreSection section, Vector3 cut, Vector3 inward, float radius)
	{
		Find();
		Open();
		int wound = FreeSlot();
		if (wound < 0)
		{
			wound = next;
			next = (next + 1) % 6;
		}
		int rx = (int)Math.Round(cut.x * 9000f);
		int ry = (int)Math.Round(cut.y * 9000f);
		int rz = (int)Math.Round(cut.z * 9000f);
		System.Random rng = new System.Random(rx * 397 + ry * 619 + rz * 1021);
		// <Stump>g__R
		float R()
		{
			return (float)rng.NextDouble();
		}
		landedOn[wound] = section;
		stumps[wound] = true;
		Vector3 at = cut + inward * (radius * 1.25f * 0.12f);
		wounds[wound] = new Vector4(at.x, at.y, at.z, radius);
		axes[wound] = new Vector4(inward.x, inward.y, inward.z, 1.25f);
		float d1 = R();
		float d2 = R();
		float d3 = R();
		Vector3 side = Vector3.Cross(inward, new Vector3(d1 - 0.5f, d2 - 0.5f, d3 - 0.5f)).normalized;
		float turn = R() * 3.1415927f;
		sides[wound] = new Vector4(side.x, side.y, side.z, turn + turn);
		foreach (Soon s in soons)
		{
			if (s.at == wound)
			{
				s.gone = true;
			}
		}
		if (KillCam.Local == null)
		{
			ShowInside(section);
			BreakBones(wound);
			Wall(wound, section);
			Draw(wound, wounds[wound], axes[wound], sides[wound]);
			Uniforms();
			return;
		}
		Soon soon = new Soon();
		soon.at = wound;
		soon.section = section;
		soon.point = cut;
		soon.stump = true;
		OnItsWay(soon, radius);
	}
}
