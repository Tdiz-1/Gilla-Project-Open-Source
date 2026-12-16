// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's metadata (no method bodies survived): the
// PUNCH MENU's punching (MonsterPlayer.MenuPunches: an ape's fists that hit other players), for an
// account that owns that menu (ModMenuAccess: PunchMenu), kept on or off between sessions.
// Nothing in a scene uses it; ModMenu's punch page toggles it and Restore puts it back once the
// account's menus are known.
using UnityEngine;

public static class GillaMenuPunching
{
	private const string Key = "Gilla.MenuPunching";

	// The account owns the punch menu (or it's the owner's: every menu).
	public static bool Owned
	{
		get { return ModMenuAccess.Owns(ModMenuAccess.PunchItem); }
	}

	// Punching on (only ever for an account that owns it). Kept for next time.
	public static bool On
	{
		get { return Owned && MonsterPlayer.MenuPunches; }
		set
		{
			bool on = value && Owned;
			MonsterPlayer.MenuPunches = on;
			PlayerPrefs.SetInt(Key, on ? 1 : 0);
			PlayerPrefs.Save();
		}
	}

	// Puts punching back as it was last time, if the account owns it (off if it doesn't).
	public static void Restore()
	{
		MonsterPlayer.MenuPunches = Owned && PlayerPrefs.GetInt(Key, 0) == 1;
	}
}
