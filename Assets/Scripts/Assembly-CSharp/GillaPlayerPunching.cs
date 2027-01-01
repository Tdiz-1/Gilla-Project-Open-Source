// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL); it matches the build method for method.
using UnityEngine;

public static class GillaPlayerPunching
{
	private const string Key = "Gilla.PlayerPunching";
	private static bool loaded;
	private static bool on = true;

	public static bool On
	{
		get
		{
			Load();
			return on;
		}
		set
		{
			Load();
			on = value;
			PlayerPrefs.SetInt(Key, value ? 1 : 0);
			PlayerPrefs.Save();
		}
	}

	private static void Load()
	{
		if (!loaded)
		{
			loaded = true;
			on = PlayerPrefs.GetInt(Key, 1) != 0;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Forget()
	{
		loaded = false;
	}
}
