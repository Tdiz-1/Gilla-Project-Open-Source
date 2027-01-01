// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaPull), not the original source: a body (GillaCorpse)
// pulled apart at its middle, a body's pulls all let go at once, and your own body drawn back when
// someone pulls at your head (PoseAway).
using UnityEngine;

public partial class GillaPull
{
	// Your hands pulling a body apart at its middle (grip: the pulling hand's hold; a pulling, b holding).
	public static void MineMiddle(GillaCorpse body, Transform grip, Transform a, Transform b, float tears)
	{
		Mine(null, body, ApePart.Head, true, grip, a, b, tears);
	}

	// Every pull on this body lets go (it's gone, or torn in two).
	public static void Done(GillaCorpse body)
	{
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

	// A body's middle: its spine, stretched across the way the body's plus-x goes; everything on the
	// spine is scaled back so it isn't stretched with it.
	private static Limb OfBodyMiddle(GillaCorpse body)
	{
		Transform spine = body.SpineBone;
		if (spine == null)
		{
			return null;
		}
		Vector3 local = spine.InverseTransformDirection(body.PlusX());
		int across = AcrossAxis(local);
		Limb l = new Limb();
		l.body = body;
		l.drawn = body.transform;
		l.spine = spine;
		l.spineAt = spine.localScale;
		l.across = across;
		l.width = Mathf.Abs(spine.lossyScale.x) * 0.156f;
		foreach (Transform child in spine)
		{
			l.onSpine.Add((child, child.localScale));
		}
		return l;
	}

	// Your own head pulled at: your body is drawn back by as far as the grip has moved since it took
	// hold (eyes: the head bone, offset: where it was from the grip then).
	private static void PoseAway(Pull p, Limb l)
	{
		if (l.eyes == null)
		{
			return;
		}
		Vector3 at = l.away.position;
		Vector3 moved = p.grip.position + l.offset - l.eyes.position;
		l.away.position = at - p.blend * moved;
	}
}
