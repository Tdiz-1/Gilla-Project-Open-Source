// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL). The PUNCH MENU's punching (MonsterPlayer.MenuPunches:
// an ape's fists that hit other players), for an account that owns that menu (ModMenuAccess: PunchMenu),
// kept on or off between sessions. ModMenu's punch page toggles it and Restore puts it back once the
// account's menus are known.
using UnityEngine;

public static class GillaMenuPunching
{
	private const string Key = "Gilla.MenuPunching";

	// The account owns the punch menu (or it's the owner's: every menu). The build reads two of
	// ModMenuAccess's flags straight (the owner's, then the punch menu's), which is what Owns does.
	public static bool Owned
	{
		get { return ModMenuAccess.Owns(ModMenuAccess.PunchItem); }
	}

	// Punching on. The build's getter and setter don't look at Owned: the punch page only shows for an
	// account that owns it, and Restore only turns it on for one.
	public static bool On
	{
		get { return MonsterPlayer.MenuPunches; }
		set
		{
			MonsterPlayer.MenuPunches = value;
			PlayerPrefs.SetInt(Key, value ? 1 : 0);
			PlayerPrefs.Save();
		}
	}

	// Turns punching back on if it was on last time and the account owns it (never turns it off).
	public static void Restore()
	{
		if (Owned && PlayerPrefs.GetInt(Key, 0) == 1)
			MonsterPlayer.MenuPunches = true;
	}
}
