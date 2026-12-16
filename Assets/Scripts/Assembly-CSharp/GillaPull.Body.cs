// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaPull (rebuilt from its metadata): a body (GillaCorpse) pulled apart at
// its middle, as an ape's can be (MineMiddle with the body; OfBodyMiddle: its spine stretches across,
// and the end of it nearer the pulling hand is drawn away with it: PoseAway); and a body's pulls
// all let go at once (Done with the body).
using System.Collections.Generic;
using UnityEngine;

public partial class GillaPull
{
	// Your hands pulling a body apart at its middle (grip: the pulling hand's hold; a pulling, b holding).
	public static void MineMiddle(GillaCorpse body, Transform grip, Transform a, Transform b, float tears)
	{
		if (body == null)
		{
			return;
		}
		Mine(null, body, ApePart.Head, true, grip, a, b, tears);
	}

	// Every pull on this body lets go (it's gone, or torn in two).
	public static void Done(GillaCorpse body)
	{
		if (body == null)
		{
			return;
		}
		for (int index = pulls.Count - 1; index >= 0; index--)
		{
			Pull p = pulls[index];
			if (p.body != body)
			{
				continue;
			}
			Finish(p);
			pulls.RemoveAt(index);
			if (p == mine)
			{
				mine = null;
			}
		}
	}

	// A body's middle: its spine, stretched across the way its wounds' plus-x goes (as an ape's).
	private static Limb OfBodyMiddle(GillaCorpse body)
	{
		Transform spine = body.Bone("spine");
		if (spine == null)
		{
			return null;
		}
		HashSet<Transform> bones = new HashSet<Transform>();
		SkinnedMeshRenderer[] renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
		for (int i = 0; i < renderers.Length; i++)
		{
			Transform[] list = renderers[i].bones;
			for (int j = 0; j < list.Length; j++)
			{
				if (list[j] != null)
				{
					bones.Add(list[j]);
				}
			}
		}
		Vector3 local = spine.InverseTransformDirection(body.PlusX());
		int across;
		if (Mathf.Abs(local.x) < Mathf.Abs(local.y) || Mathf.Abs(local.x) < Mathf.Abs(local.z))
		{
			across = Mathf.Abs(local.z) <= Mathf.Abs(local.y) ? 1 : 2;
		}
		else
		{
			across = 0;
		}
		Limb l = new Limb();
		l.body = body;
		l.part = 0;
		l.drawn = body.transform;
		l.spine = spine;
		l.spineAt = spine.localScale;
		l.across = across;
		l.width = Mathf.Abs(spine.lossyScale.x) * MiddleWide;
		l.eyes = body.HeadBone;
		foreach (Transform child in spine)
		{
			if (bones.Contains(child))
			{
				l.onSpine.Add((child, child.localScale));
			}
		}
		return l;
	}

	// The end of a body pulled apart that's nearer the pulling hand (its head end, or its hips) is drawn
	// along with the hand, by half the stretch (the spine takes the rest). Not a bone that's falling
	// about on its own (a ragdoll's that isn't held still).
	private static void PoseAway(Pull p, Limb l)
	{
		if (l.body == null || p.pulling == null || p.holding == null)
		{
			return;
		}
		if (l.away == null)
		{
			Transform head = l.eyes;
			Transform hips = l.body.Bone("hips");
			if (hips == null)
			{
				hips = l.body.Bone("pelvis");
			}
			Transform pick = head;
			if (hips != null && (head == null || (hips.position - p.pulling.position).sqrMagnitude < (head.position - p.pulling.position).sqrMagnitude))
			{
				pick = hips;
			}
			if (pick == null || pick == l.spine)
			{
				return;
			}
			Rigidbody rb = pick.GetComponent<Rigidbody>();
			if (rb != null && !rb.isKinematic)
			{
				return;
			}
			l.away = pick;
			l.awayAt = pick.localPosition;
		}
		float stretch = Mathf.Max(0f, (p.pulling.position - p.holding.position).magnitude - p.start) * Mathf.Clamp01(p.blend);
		l.away.localPosition = l.awayAt;
		l.away.position = l.away.position + p.way * (stretch * 0.5f);
	}
}
