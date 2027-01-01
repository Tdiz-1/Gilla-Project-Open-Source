// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build: the fingertips the keys share. A key with no fingertips of its own
// (made at runtime, or its ape's hands remade) borrows the ones another key has (the first-person ape's
// index fingertips); each key looks at most once a second.
using UnityEngine;

public partial class PressKey
{
	private static Transform[] shared;
	private float nextBorrow;

	// The keys' shared fingertips (the first that can press), found if need be.
	public static Transform[] Fingertips
	{
		get
		{
			if (!Pointing(shared))
			{
				PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsInactive.Include, FindObjectsSortMode.None);
				for (int i = 0; i < keys.Length; i++)
				{
					PressKey k = keys[i];
					if (Pointing(k.fingertips))
					{
						shared = k.fingertips;
						break;
					}
				}
			}
			return shared;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetShared()
	{
		shared = null;
	}

	// Takes the keys' shared fingertips, finding them if need be. True once it has some that work.
	private bool Borrow()
	{
		if (Time.unscaledTime < nextBorrow)
		{
			return false;
		}
		nextBorrow = Time.unscaledTime + 1f;
		if (!Pointing(shared))
		{
			PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < keys.Length; i++)
			{
				PressKey k = keys[i];
				if (k != this && Pointing(k.fingertips))
				{
					shared = k.fingertips;
					break;
				}
			}
		}
		if (!Pointing(shared))
		{
			return false;
		}
		fingertips = shared;
		return true;
	}

	// Whether these are fingertips at all (at least one still there).
	private static bool Pointing(Transform[] tips)
	{
		if (tips == null)
		{
			return false;
		}
		for (int i = 0; i < tips.Length; i++)
		{
			if (tips[i] != null)
			{
				return true;
			}
		}
		return false;
	}
}
