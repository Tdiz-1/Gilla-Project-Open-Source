// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// What you let go of may be taken by something of yours as you let go (LettingGo: a backpack over your
// shoulder, GillaBackpack.LetGo), a hand that closes on nothing may reach for something of yours (Reaching:
// GillaBackpack.Reaching) or be handed something made there for it (Dispensing: GillaBalloonBucket's water
// balloons), how a held thing sits in the hand is told to it (InHand) so the room sees it in your hand, and
// a thing with a hold of its own (ShapeOf: a gun, a water balloon, an egg) is turned and placed to it (Grasp).
using System;
using UnityEngine;

public partial class GillaHands
{
	// Letting go of a thing (the thing, where the hand is, how fast it's going): true when it took it
	// (the hand then neither lets it fly nor makes a put-down sound). Set by what wants it (GillaBackpack).
	public static Func<GillaItem, Vector3, Vector3, bool> LettingGo;
	// A hand closing on nothing (the hand: 0 left, 1 right, 2 the mouse's; where it is): something to
	// put in it, or null. Set by what has something (GillaBackpack).
	public static Func<int, Vector3, GillaItem> Reaching;
	// A hand closing on nothing, with nothing of yours to reach for either (the hand; where it is): a thing
	// just made there for it to take, or null. Set by what hands things out (GillaBalloonBucket's Hook: a
	// water balloon out of SANDBOX's splash bucket).
	public static Func<int, Vector3, GillaItem> Dispensing;

	// How the thing sits in the hand now, from the rig's hand (NetworkBootstrap's), for the room.
	internal static void InHand(int h, GillaItem item)
	{
		Transform hand = null;
		if (h != 2 && NetworkBootstrap.Instance != null)
		{
			hand = h != 0 ? NetworkBootstrap.Instance.rightHand : NetworkBootstrap.Instance.leftHand;
		}
		if (hand == null)
		{
			return;
		}
		Quaternion back = Quaternion.Inverse(hand.rotation);
		item.InHandAt = back * (item.transform.position - hand.position);
		item.InHandTurn = back * item.transform.rotation;
	}

	// The hold a thing has of its own (how the fingers wrap it), or null.
	public static ToyHold ShapeOf(GillaItem item)
	{
		if (item == null)
		{
			return null;
		}
		if (IsGlock(item))
		{
			return ToyHold.Glock;
		}
		GillaWaterBalloon balloon;
		if (item.TryGetComponent<GillaWaterBalloon>(out balloon))
		{
			return ToyHold.Balloon;
		}
		GillaEgg egg;
		if (item.TryGetComponent<GillaEgg>(out egg))
		{
			return ToyHold.Egg;
		}
		return null;
	}

	// Where (at) and how turned (turn) a thing sits in a hand by its hold (its own, if hold is null): a gun by
	// its grip (GillaGlock), anything else with its ball or capsule's middle at the hold's place. The hold, or
	// null when it has none (at and turn are then left).
	public static ToyHold Grasp(GillaItem item, bool left, ToyHold hold, ref Vector3 at, ref Quaternion turn)
	{
		if (hold == null)
		{
			hold = ShapeOf(item);
			if (hold == null)
			{
				return null;
			}
		}
		if (GlockGrasp(item, left ? 0 : 1, hold, ref at, ref turn))
		{
			return hold;
		}
		// RECOVERY: unsure — the product's order (tilt first, then the look) read from register shuffles.
		turn = Quaternion.AngleAxis(hold.tilt, Vector3.right) * Quaternion.LookRotation(Vector3.up, Vector3.forward);
		Vector3 middle = item.transform.position;
		SphereCollider ball = item.GetComponentInChildren<SphereCollider>(true);
		CapsuleCollider capsule = item.GetComponentInChildren<CapsuleCollider>(true);
		if (ball != null)
		{
			middle = ball.transform.TransformPoint(ball.center);
		}
		else if (capsule != null)
		{
			middle = capsule.transform.TransformPoint(capsule.center);
		}
		Vector3 place = hold.Offset(left ? 1f : -1f, 1f);
		at = place - turn * (Quaternion.Inverse(item.transform.rotation) * (middle - item.transform.position));
		return hold;
	}

	// ---- GillaGlock: the build asks a held gun where its grip puts it (GillaGlock.Grip). ----
	private static bool IsGlock(GillaItem item)
	{
		return item != null && item.TryGetComponent<GillaGlock>(out _);
	}

	// The build: item.TryGetComponent<GillaGlock>(out g) → g.Grip(hand, out at, out turn) (each frame).
	private static void GlockGrip(GillaItem item, int hand, ref Vector3 at, ref Quaternion turn)
	{
		if (item != null && item.TryGetComponent<GillaGlock>(out GillaGlock g))
		{
			g.Grip(hand, out at, out turn);
		}
	}

	// The build: item.TryGetComponent<GillaGlock>(out g) → g.Grip(hand, hold, out at, out turn); true when it's a gun.
	private static bool GlockGrasp(GillaItem item, int hand, ToyHold hold, ref Vector3 at, ref Quaternion turn)
	{
		if (item == null || !item.TryGetComponent<GillaGlock>(out GillaGlock g))
		{
			return false;
		}
		g.Grip(hand, hold, out at, out turn);
		return true;
	}
}
