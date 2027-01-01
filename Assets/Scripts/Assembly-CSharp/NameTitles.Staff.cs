// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (NameTitles.c.txt): the staff titles.
// MODERATOR comes with the "ModeratorTag" item, ADMIN with "AdminTag"; OWNER and DEV may be worn by the owner
// (the owner menu). Like VIP, MODERATOR and ADMIN are put on by themselves once, the first time the account gets
// them (unless a title you may wear is already on).
using System;
using UnityEngine;

public static partial class NameTitles
{
    // ADMIN's highlight (white), instead of the usual paler colour.
    private static readonly Color32 AdminLight = new Color32(0xff, 0xff, 0xff, 0xff);
    // RECOVERY: kept for project callers (not in build) - the build uses the literals.
    public const string ModKey = "Gilla.TitleModGiven";
    public const string AdminKey = "Gilla.TitleAdminGiven";

    // The titles the owner may wear by the owner menu: OWNER and DEV.
    public static bool OwnersWear(int id)
    {
        return (id & ~4) == 1;
    }

    // RECOVERY: kept for project callers (not in build).
    public static bool IsStaff(int id)
    {
        return id == Owner || id == Dev || id == Moderator || id == Admin;
    }

    // RECOVERY: kept for project callers (not in build) - GillaCloud passes the server's roles. The build gives
    // staff titles only by their items (Adopt), so this just re-runs the one-time gifts.
    public static void SetRoles(string[] roles)
    {
        GiveModerator();
        GiveAdmin();
    }

    public static void GiveModerator()
    {
        if (PlayerPrefs.GetInt("Gilla.TitleModGiven", 0) == 1)
        {
            return;
        }
        if (!Given(Moderator))
        {
            return;
        }
        PlayerPrefs.SetInt("Gilla.TitleModGiven", 1);
        if (Worn != 0 && MayWear(Worn))
        {
            PlayerPrefs.Save();
            return;
        }
        Wear(Moderator);
    }

    public static void GiveAdmin()
    {
        if (PlayerPrefs.GetInt("Gilla.TitleAdminGiven", 0) == 1)
        {
            return;
        }
        if (!Given(Admin))
        {
            return;
        }
        PlayerPrefs.SetInt("Gilla.TitleAdminGiven", 1);
        if (Worn != 0 && MayWear(Worn))
        {
            PlayerPrefs.Save();
            return;
        }
        Wear(Admin);
    }
}
