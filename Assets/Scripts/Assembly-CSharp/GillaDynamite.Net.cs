// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaDynamite (rebuilt from its metadata): a stick that comes into the room
// already lit or gone off is shown so (Spawned), and a bang another player's stick sends is looked at
// first (WentOffThere): it's from the stick's holder (GillaNetGuard.Holder, with the hand-over's
// grace), near the stick, not in the spawn room, and the stick's been burning a while (litSince) or
// another bang was just near it (blastNearAt: a chain). What fails is only ignored.
using Fusion;
using UnityEngine;

public partial class GillaDynamite
{
	private const float BangReach = 4f;      // a bang this near where the stick is here (m)
	private const float ChainHeard = 3f;     // a bang near this long ago lets a stick go off at once (s)
	private readonly GillaNetGuard.Holder holder = new GillaNetGuard.Holder();
	private float litSince = -1f;
	private float blastNearAt = -100f;

	public override void Spawned()
	{
		All.RemoveAll(d => d == null);
		holder.Watch(Object);
		if (Lit && !Blown)
		{
			litSince = Time.time - Mathf.Clamp01(Burn) * fuseSeconds;
			shownLit = true;   // lit before you came: no fuse catching now
		}
		if (Blown)
		{
			wentOff = true;   // gone off before you came: no bang now, just gone
		}
		Show();
	}

	// Once a frame: who holds it, and since when it's been burning.
	private void Watch()
	{
		if (Live)
		{
			holder.Watch(Object);
		}
		if (IsLit)
		{
			if (litSince < 0f)
			{
				litSince = Time.time;
			}
		}
		else
		{
			litSince = -1f;
		}
	}

	// Another stick went off at `at`: heard here (a chain may set this one off at once).
	private void HeardBlast(Vector3 at)
	{
		if ((transform.position - at).sqrMagnitude <= chainRadius * chainRadius * 4f)
		{
			blastNearAt = Time.time;
		}
	}

	// Whether a bang at `at`, from that player, is this stick's.
	private bool WentOffThere(Vector3 at, PlayerRef from)
	{
		if (wentOff)
		{
			return false;
		}
		if (Object == null || !Object.IsValid)
		{
			return false;
		}
		if (from != Object.StateAuthority && !holder.Is(Object, from))
		{
			return false;
		}
		if (InSpawn(at))
		{
			return false;
		}
		if ((at - Where).sqrMagnitude > BangReach * BangReach && (at - transform.position).sqrMagnitude > BangReach * BangReach)
		{
			return false;
		}
		bool burntDown = litSince >= 0f && Time.time - litSince >= fuseSeconds * 0.4f;
		bool chained = Time.time - blastNearAt < ChainHeard;
		bool saysSo = Lit && Burn >= 0.99f;
		return burntDown || chained || saysSo;
	}
}
