// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// This file holds only members the build does NOT have. Older project scripts still call them, so each one is a
// thin wrapper onto the build's own members. Drop them once their callers are rebuilt.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

public partial class GillaWounds
{
	// RECOVERY: kept for project callers (not in build) — the number of kerf slots (kerfCuts.Length).
	public const int Kerfs = 2;

	// RECOVERY: kept for project callers (not in build). OpenKerfs' result: enumerates the build's tuples, and reads
	// as the open slot numbers for older callers.
	internal sealed class OpenKerfList : IEnumerable<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)>, IEnumerable<int>
	{
		private readonly List<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)> all;

		public OpenKerfList(IEnumerable<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)> from)
		{
			all = new List<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)>(from);
		}

		public List<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)>.Enumerator GetEnumerator()
		{
			return all.GetEnumerator();
		}

		IEnumerator<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)> IEnumerable<(int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3)>.GetEnumerator()
		{
			return all.GetEnumerator();
		}

		IEnumerator<int> IEnumerable<int>.GetEnumerator()
		{
			foreach ((int, GoreSection, GillaRip.Along, Vector3, Vector3, Vector3) k in all)
			{
				yield return k.Item1;
			}
		}

		IEnumerator IEnumerable.GetEnumerator()
		{
			return all.GetEnumerator();
		}
	}

	// RECOVERY: kept for project callers (not in build) — the section an open kerf slot is sawing.
	public GoreSection KerfSection(int slot)
	{
		return slot >= 0 && slot < kerfCuts.Length && kerfCuts[slot] != null ? kerfCuts[slot].section : GoreSection.Torso;
	}

	// RECOVERY: kept for project callers (not in build) — whether any body's saw cut made this mesh.
	internal static bool SawMade(Mesh m)
	{
		if (m == null)
		{
			return false;
		}
		foreach (GillaWounds w in UnityEngine.Object.FindObjectsByType<GillaWounds>(FindObjectsSortMode.None))
		{
			if (w.MadeBySaw(m))
			{
				return true;
			}
		}
		return false;
	}

	// RECOVERY: kept for project callers (not in build) — where the saw is against the body, by Shape.
	internal bool SawSurface(Vector3 at, float reach, out GoreSection section, out string bone, out Vector3 world, out Vector3 normal, out float inside)
	{
		Find();
		float best;
		bool ok = Shape(at, reach, out section, out bone, out world, out normal, out best);
		inside = ok ? -best : 0f;
		return ok && bone != null;
	}

	// RECOVERY: kept for project callers (not in build) — world to body (rest pose) by a bone, onto OnBody.
	internal Vector3 BodyPoint(string bone, Vector3 world)
	{
		return bone != null && bones.ContainsKey(bone) ? OnBody(bone, world) : world;
	}

	// RECOVERY: kept for project callers (not in build) — a world way in the body's rest pose, by a bone.
	internal Vector3 BodyWay(string bone, Vector3 worldWay)
	{
		if (bone == null || !bones.TryGetValue(bone, out (Transform bone, Matrix4x4 bind) b) || b.bone == null)
		{
			return worldWay.normalized;
		}
		Vector3 local = b.bone.InverseTransformVector(worldWay);
		return b.bind.inverse.MultiplyVector(local).normalized;
	}

	// RECOVERY: kept for project callers (not in build) — body units in a metre, by a bone.
	internal float BodyUnits(string bone)
	{
		if (bone == null || !bones.TryGetValue(bone, out (Transform bone, Matrix4x4 bind) b) || b.bone == null)
		{
			return 1f;
		}
		float m = b.bone.TransformVector(b.bind.MultiplyVector(Vector3.right)).magnitude;
		return m > 1e-6f ? 1f / m : 1f;
	}

	// RECOVERY: kept for project callers (not in build) — body (rest pose) to world by a bone, onto World.
	internal Vector3 WorldPoint(string bone, Vector3 body)
	{
		return bone != null && bones.ContainsKey(bone) ? World(bone, body) : body;
	}

	// RECOVERY: kept for project callers (not in build) — a body way in the world, by a bone.
	internal Vector3 WorldWay(string bone, Vector3 bodyWay)
	{
		if (bone == null || !bones.TryGetValue(bone, out (Transform bone, Matrix4x4 bind) b) || b.bone == null)
		{
			return bodyWay.normalized;
		}
		return b.bone.TransformVector(b.bind.MultiplyVector(bodyWay)).normalized;
	}

	// RECOVERY: kept for project callers (not in build) — a body-space plane in the world, by a bone.
	internal bool WorldPlane(string bone, GillaRip.Along along, out Vector3 n, out float off)
	{
		n = Vector3.up;
		off = 0f;
		Find();
		if (bone == null || !bones.TryGetValue(bone, out (Transform bone, Matrix4x4 bind) b) || b.bone == null)
		{
			return false;
		}
		Vector3 wn = WorldWay(bone, along.n);
		if (wn.sqrMagnitude < 1e-8f)
		{
			return false;
		}
		n = wn.normalized;
		off = Vector3.Dot(n, WorldPoint(bone, along.n * along.off));
		return true;
	}

	// RECOVERY: kept for project callers (not in build) — the section's part is off but a sawn stump of it is left.
	internal bool StumpLeft(GoreSection s)
	{
		if (s == GoreSection.Torso)
		{
			return false;
		}
		ApePart part = s == GoreSection.Head ? ApePart.Head : (s == GoreSection.ArmL ? ApePart.ArmL : ApePart.ArmR);
		return Off(part) && Stump(part);
	}

	// RECOVERY: kept for project callers (not in build). The build hands stumps over with TakeStumps(GillaWounds);
	// the old corpse code keeps a per-part plane dictionary instead. The full saw list is remembered alongside it.
	private static readonly ConditionalWeakTable<Dictionary<ApePart, GillaRip.Along>, List<(GillaRip.Along along, int keep)>[]> stumpLists = new ConditionalWeakTable<Dictionary<ApePart, GillaRip.Along>, List<(GillaRip.Along along, int keep)>[]>();

	internal Dictionary<ApePart, GillaRip.Along> StumpPlanes()
	{
		Dictionary<ApePart, GillaRip.Along> planes = new Dictionary<ApePart, GillaRip.Along>();
		List<(GillaRip.Along along, int keep)>[] copy = new List<(GillaRip.Along along, int keep)>[sawnAt.Length];
		for (int i = 0; i < sawnAt.Length; i++)
		{
			copy[i] = new List<(GillaRip.Along along, int keep)>(sawnAt[i]);
			if (sawnAt[i].Count > 0)
			{
				planes[(ApePart)i] = sawnAt[i][sawnAt[i].Count - 1].along;
			}
		}
		stumpLists.Add(planes, copy);
		return planes;
	}

	// RECOVERY: kept for project callers (not in build) — see StumpPlanes.
	internal void TakeStumps(Dictionary<ApePart, GillaRip.Along> planes)
	{
		if (planes == null)
		{
			return;
		}
		if (stumpLists.TryGetValue(planes, out List<(GillaRip.Along along, int keep)>[] lists))
		{
			for (int i = 0; i < sawnAt.Length && i < lists.Length; i++)
			{
				sawnAt[i].Clear();
				sawnAt[i].AddRange(lists[i]);
			}
			return;
		}
		foreach (KeyValuePair<ApePart, GillaRip.Along> kv in planes)
		{
			// RECOVERY: unsure — no saw list was remembered; keep the body's side (1).
			sawnAt[(int)kv.Key].Add((kv.Value, 1));
		}
	}

	// RECOVERY: kept for project callers (not in build) — the old five-field shape list (with each shape's bone),
	// filled from the build's Shapes.
	public void Shapes(List<(GoreSection section, string bone, Vector3 a, Vector3 b, float radius)> into)
	{
		if (into == null)
		{
			return;
		}
		List<(GoreSection section, Vector3 a, Vector3 b, float radius)> got = new List<(GoreSection section, Vector3 a, Vector3 b, float radius)>();
		Shapes(got);
		into.Clear();
		foreach ((GoreSection section, Vector3 a, Vector3 b, float radius) s in got)
		{
			into.Add((s.section, SawBone(s.section, (s.a + s.b) * 0.5f), s.a, s.b, s.radius));
		}
	}

	// RECOVERY: kept for project callers (not in build) — the old test for skins that draw their own look in the
	// shader (Gilla/Skin*, Gilla/GlowUnlit).
	internal static bool OwnLook(Material m)
	{
		if (m == null || m.shader == null)
		{
			return false;
		}
		string n = m.shader.name;
		return n.StartsWith("Gilla/Skin", StringComparison.Ordinal) || n == "Gilla/GlowUnlit";
	}

	// RECOVERY: kept for project callers (not in build) — a fur material copied onto the gore asset's wound shader.
	internal static Material WoundedLike(Material from)
	{
		if (from == null)
		{
			return null;
		}
		Material m = new Material(from);
		GillaGoreAssets a = Assets;
		Shader wounded = a != null && a.wound != null ? a.wound.shader : null;
		if (wounded != null && wounded.isSupported)
		{
			m.shader = wounded;
		}
		return m;
	}
}
