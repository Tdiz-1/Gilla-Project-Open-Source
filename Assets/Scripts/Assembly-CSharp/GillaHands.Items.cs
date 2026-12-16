// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaHands (rebuilt from its metadata): what you let go of may be taken by
// something of yours as you let go (LettingGo: a backpack over your shoulder, GillaBackpack.LetGo),
// a hand that closes on nothing may reach for something of yours (Reaching: GillaBackpack.Reaching)
// or be handed something made there for it (Dispensing: GillaBalloonBucket's water balloons),
// and how a held thing sits in the hand is told to it (InHand) so the room sees it in your hand.
using System;
using UnityEngine;

public partial class GillaHands
{
	// Letting go of a thing (the thing, where the hand is, how fast it's going): true when it took it
	// (the hand then makes no put-down sound). Set by what wants it (GillaBackpack).
	public static Func<GillaItem, Vector3, Vector3, bool> LettingGo;
	// A hand closing on nothing (the hand: 0 left, 1 right, 2 the mouse's; where it is): something to
	// put in it, or null. Set by what has something (GillaBackpack).
	public static Func<int, Vector3, GillaItem> Reaching = GillaBackpack.Reaching;
	// A hand closing on nothing, with nothing of yours to reach for either (the hand; where it is): a thing
	// just made there for it to take, or null. Set by what hands things out (GillaBalloonBucket's Hook: a
	// water balloon out of SANDBOX's splash bucket).
	public static Func<int, Vector3, GillaItem> Dispensing;

	// How the thing sits in the hand now (from the hand's point, in the hand's turn), for the room.
	internal static void InHand(int h, GillaItem item)
	{
		if (you == null || item == null || h < 0 || h > 2)
		{
			return;
		}
		Quaternion back = Quaternion.Inverse(you.Turn(h));
		item.InHandAt = you.heldAt[h] + back * you.settling[h];
		item.InHandTurn = you.heldTurn[h];
	}

	private GillaItem ReachFor(int h, Vector3 at)
	{
		GillaItem found = null;
		try
		{
			found = Reaching(h, at);
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return null;
		}
		if (found == null || found.Gone || found.Swallowed || found.HeldByOther || !Allowed(found))
		{
			return null;
		}
		for (int i = 0; i < holding.Length; i++)
		{
			if (holding[i] == found)
			{
				return null;
			}
		}
		return found;
	}

	private GillaItem DispenseFor(int h, Vector3 at)
	{
		GillaItem made = null;
		try
		{
			made = Dispensing(h, at);
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return null;
		}
		if (made == null || made.Gone || made.Swallowed)
		{
			return null;
		}
		return made;
	}

	private static bool LetGoInto(GillaItem item, Vector3 hand, Vector3 velocity)
	{
		if (LettingGo == null || item == null)
		{
			return false;
		}
		try
		{
			return LettingGo(item, hand, velocity);
		}
		catch (Exception e)
		{
			Debug.LogException(e);
			return false;
		}
	}
}
