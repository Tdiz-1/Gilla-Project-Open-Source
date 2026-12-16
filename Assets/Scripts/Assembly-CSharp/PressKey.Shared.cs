// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's later PressKey (rebuilt from its metadata): a key with no fingertips of its own
// (made at runtime, or its ape's hands remade) borrows the ones the keys share: the first-person
// ape's index fingertips, from any key that has them (looked for at most once a second, by one key for all).
// While those fingertips are still there but switched off (the first-person ape hidden, e.g. while
// playing a monster) nothing could press a key anyway, so no key looks for others until they come back.
using UnityEngine;

public partial class PressKey
{
	private static Transform[] shared;
	// One search for all the keys, not one each: hundreds of keys searching the scene every second was a hitch.
	private static float nextBorrow;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetShared()
	{
		shared = null;
		nextBorrow = 0f;
	}

	// Takes the keys' shared fingertips, finding them if need be. True once it has some that work.
	private bool Borrow()
	{
		if (Pointing(fingertips))
		{
			return true;
		}
		if (!Pointing(shared))
		{
			// Still there, only switched off: wait for them to come back on rather than search the scene.
			if (Alive(shared))
			{
				return false;
			}
			shared = null;
			if (Time.unscaledTime < nextBorrow)
			{
				return false;
			}
			nextBorrow = Time.unscaledTime + 1f;
			PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsSortMode.None);
			Transform[] resting = null;
			for (int i = 0; i < keys.Length; i++)
			{
				PressKey k = keys[i];
				if (k == null || k == this)
				{
					continue;
				}
				if (Pointing(k.fingertips))
				{
					shared = k.fingertips;
					break;
				}
				if (resting == null && Alive(k.fingertips))
				{
					resting = k.fingertips;
				}
			}
			if (shared == null)
			{
				// None on right now: remember the switched-off ones so the keys wait for them instead of searching.
				shared = resting;
				return false;
			}
		}
		fingertips = shared;
		return true;
	}

	// Whether these are fingertips that can press (at least one there and in the world).
	private static bool Pointing(Transform[] tips)
	{
		if (tips == null)
		{
			return false;
		}
		for (int i = 0; i < tips.Length; i++)
		{
			if (tips[i] != null && tips[i].gameObject.activeInHierarchy)
			{
				return true;
			}
		}
		return false;
	}

	// Whether any of these fingertips still exists (switched on or not).
	private static bool Alive(Transform[] tips)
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
