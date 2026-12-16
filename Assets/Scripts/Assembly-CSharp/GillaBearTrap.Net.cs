// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later GillaBearTrap (rebuilt from its metadata): once it's set (or shut) and
// lying still it settles where it lies (pinned there: what walks into it doesn't kick it about) till
// it's taken; it's spent once it's sprung; and a springing another player sends is looked at first
// (near its mouth, not too often). What fails is only ignored.
using Fusion;
using UnityEngine;

public partial class GillaBearTrap
{
	private const float SettleAfter = 0.5f;   // lying still this long, set or shut, it settles (s)
	private const float SprungReach = 1.5f;   // sprung this near its mouth (m, the network's lag)
	private bool handWasOn;
	private Vector3 restAt;
	private float restFor;

	// It's been sprung: shut, and it'll be gone.
	public bool Spent
	{
		get { return sprung || Now == IsSprung; }
	}

	private void Settles()
	{
		if (item == null || !item.Mine)
		{
			return;
		}
		bool lying = item.Hand < 0 && !item.Swallowed && !item.Gone;
		bool settle = false;
		if (lying)
		{
			Vector3 p = transform.position;
			if ((p - restAt).sqrMagnitude > 0.0004f)
			{
				restAt = p;
				restFor = 0f;
			}
			else
			{
				restFor += Time.deltaTime;
			}
			settle = Now != Lying && restFor >= SettleAfter && Vector3.Dot(transform.up, Vector3.up) > 0.85f;
		}
		else
		{
			restFor = 0f;
			restAt = transform.position;
		}
		if (settle == item.Pinned)
		{
			return;
		}
		item.Pinned = settle;
		if (!Live && item.Body != null)
		{
			if (settle)
			{
				item.Body.isKinematic = true;
			}
			else if (lying)
			{
				item.Body.isKinematic = false;
				item.Body.WakeUp();
			}
		}
	}

	private bool SprungThere(Vector3 at, PlayerRef from)
	{
		if (sprung)
		{
			return true;   // already shut here: nothing more happens
		}
		Transform t = pan != null ? pan : transform;
		if ((at - t.position).sqrMagnitude > SprungReach * SprungReach)
		{
			GillaNetGuard.Ignore(this, "a springing far from it", 3);
			return false;
		}
		return GillaNetGuard.Spend(from, GillaNetGuard.Kind.Stood, 1f, 3f);
	}
}
