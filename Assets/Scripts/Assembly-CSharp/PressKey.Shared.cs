// The shipped build's later PressKey (rebuilt from its metadata): a key with no fingertips of its own
// (made at runtime, or its ape's hands remade) borrows the ones the keys share: the first-person
// ape's index fingertips, from any key that has them (looked for at most once a second).
using UnityEngine;

public partial class PressKey
{
	private static Transform[] shared;
	private float nextBorrow;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ForgetShared()
	{
		shared = null;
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
			shared = null;
			if (Time.unscaledTime < nextBorrow)
			{
				return false;
			}
			nextBorrow = Time.unscaledTime + 1f;
			PressKey[] keys = FindObjectsByType<PressKey>(FindObjectsSortMode.None);
			for (int i = 0; i < keys.Length; i++)
			{
				PressKey k = keys[i];
				if (k != null && k != this && Pointing(k.fingertips))
				{
					shared = k.fingertips;
					break;
				}
			}
			if (shared == null)
			{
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
}
