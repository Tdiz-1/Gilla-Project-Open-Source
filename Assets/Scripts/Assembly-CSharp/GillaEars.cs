// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
using UnityEngine;

public static class GillaEars
{
	private static AudioListener last;

	public static AudioListener Listening
	{
		get
		{
			if (last != null && last.isActiveAndEnabled)
			{
				return last;
			}
			last = null;
			AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
			for (int i = 0; i < listeners.Length; i++)
			{
				AudioListener listener = listeners[i];
				if (listener.isActiveAndEnabled)
				{
					last = listener;
					break;
				}
			}
			return last;
		}
	}
}
