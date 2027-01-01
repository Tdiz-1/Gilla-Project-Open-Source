// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64): GillaItem going out of sight and back
// (eaten, stashed, gone into a backpack), plus a few private stand-ins for members the build calls
// in classes the project doesn't have them in yet.
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class GillaItem
{
	// The mouse hand (GillaHands' third, on a PC): held this far in front of the eyes (as GillaHands.Point).
	// RECOVERY: kept for project callers (not in build)
	internal static readonly Vector3 MouseHandFromEyes = new Vector3(0.1f, -0.12f, 0.45f);

	// RECOVERY: kept for project callers (not in build) — GillaHands: only staff take a StaffOnly thing.
	internal static bool StaffHere
	{
		get { return ModMenuAccess.IsOwner; }
	}

	// RECOVERY: kept for project callers (not in build) — GillaItemNet calls it when it's put somewhere
	// new; the build has no "born" height (Lost uses FallRespawn's), so all that's left is its stir.
	public void BornHere()
	{
		stirred = Time.time;
	}

	// Out of sight: its renderers (those showing) off, kept to show again.
	private void Hide()
	{
		for (int i = 0; i < renderers.Length; i++)
		{
			Renderer r = renderers[i];
			if (r != null && r.enabled)
			{
				r.enabled = false;
				hidden.Add(r);
			}
		}
	}

	// Gone into a stash (GillaStash).
	public void Stashed()
	{
		throwWaits = false;
		Swallowed = true;
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		ShowGone();
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
	}

	// Back out of a stash: seen, and in the world again.
	public void Unstashed()
	{
		Swallowed = false;
		Gone = false;
		foreach (Renderer r in hidden)
		{
			if (r != null)
			{
				r.enabled = true;
			}
		}
		hidden.Clear();
		if (Hand >= 0 || Worn)
		{
			return;
		}
		for (int i = 0; i < Colliders.Length; i++)
		{
			if (Colliders[i] != null)
			{
				Colliders[i].enabled = true;
			}
		}
	}

	public void ShowSwallowed()
	{
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		Swallowed = true;
		for (int i = 0; i < Colliders.Length; i++)
		{
			Colliders[i].enabled = false;
		}
	}

	public void ShowGone()
	{
		Swallowed = false;
		Gone = true;
		Hide();
		for (int i = 0; i < Colliders.Length; i++)
		{
			Colliders[i].enabled = false;
		}
	}

	// Gone here (into a backpack, ...).
	public void GoneHere()
	{
		throwWaits = false;
		if (Hand >= 0)
		{
			GillaHands.Drop(this);
		}
		ShowGone();
		Body.isKinematic = true;
		Body.interpolation = RigidbodyInterpolation.None;
	}

	// ---- stand-ins for members the build calls that the project lacks ----

	// RECOVERY: the project's NetworkBootstrap.Lobby has no Pvp (the build's is 4).
	private const NetworkBootstrap.Lobby PvpLobby = (NetworkBootstrap.Lobby)4;

	// RECOVERY: stand-in for ModMenuAccess.RowRing (missing in the project): the build's is a static
	// staff flag of ModMenuAccess, or the editor.
	private static bool RowRing
	{
		get { return ModMenuAccess.RowRing; }   // the build's ModMenuAccess.RowRing (owner's PlayFab account only)
	}

	private static bool OwnersNow(GillaItemNet net)
	{
		return net != null && net.OwnersNow;
	}

	private static void NetPlaceHere(GillaItemNet net)
	{
		if (net != null)
		{
			net.PlaceHere();
		}
	}

	// The build reads FallRespawn.LostBelow here.
	private static float LostBelow
	{
		get { return FallRespawn.LostBelow; }
	}
}
