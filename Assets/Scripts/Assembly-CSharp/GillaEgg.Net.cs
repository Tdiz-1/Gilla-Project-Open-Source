// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaEgg (rebuilt from its metadata): an egg broken on another player's
// screen is looked at first: it's broken by whoever has it (GillaNetGuard.Holder, with the hand-over's
// grace), near where it is, not too often; and the one it's said to have broken on is there to be
// stained (else it's just broken). What fails is only ignored.
using Fusion;
using UnityEngine;

public partial class GillaEgg
{
	private const float BreakReach = 3f;    // broken this near where it is here (m, the network's lag)
	private const float OnSomeone = 2.5f;   // ...on someone this near it
	private readonly GillaNetGuard.Holder holder = new GillaNetGuard.Holder();

	private bool BrokeThere(Vector3 at, ref int player, PlayerRef from)
	{
		if (broke || Object == null || !Object.IsValid)
		{
			return false;
		}
		if (from != Object.StateAuthority && !holder.Is(Object, from))
		{
			GillaNetGuard.Ignore(this, "a break from someone without it", 3);
			return false;
		}
		if (!GillaNetGuard.Spend(from, GillaNetGuard.Kind.Egg, 2f, 4f))
		{
			return false;
		}
		if ((at - transform.position).sqrMagnitude > BreakReach * BreakReach)
		{
			GillaNetGuard.Ignore(this, "a break far from it", 3);
			return false;
		}
		if (player >= 0)
		{
			int who = player;
			NetworkApe ape = NetworkApe.All.Find(a => a != null && a.Object != null && a.Object.InputAuthority.PlayerId == who);
			if (ape == null || ape.head == null || (ape.head.position - at).sqrMagnitude > OnSomeone * OnSomeone)
			{
				player = -1;   // nobody there to stain: just broken
			}
		}
		return true;
	}
}
