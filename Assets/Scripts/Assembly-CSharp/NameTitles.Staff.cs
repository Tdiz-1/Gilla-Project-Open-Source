// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build additions to NameTitles: the staff titles.
// MODERATOR comes with the server's moderator item, ADMIN with the owner menu the server granted;
// the owner may wear the staff titles too. Like VIP, each is put on by itself once, the first time
// the account gets it (unless a title you may wear is already on).
using UnityEngine;

public static partial class NameTitles
{
    // ADMIN's highlight: gold over its red, instead of the usual paler red.
    public static readonly Color32 AdminLight = new Color32(0xff, 0xe4, 0x7a, 0xff);
    public const string ModKey = "Gilla.TitleModGiven";
    public const string AdminKey = "Gilla.TitleAdminGiven";

    // The titles the owner may wear: the staff ones (not the earned or bought ones).
    public static bool OwnersWear(int id)
    {
        return id == Owner || id == Dev || id == Moderator || id == Admin;
    }

    public static void GiveModerator()
    {
        if (!Given(Moderator))
        {
            return;
        }
        GiveOnce(ModKey, Moderator);
    }

    public static void GiveAdmin()
    {
        if (!Given(Admin))
        {
            return;
        }
        GiveOnce(AdminKey, Admin);
    }

    private static void GiveOnce(string key, int id)
    {
        if (PlayerPrefs.GetInt(key, 0) == 1)
        {
            return;
        }
        PlayerPrefs.SetInt(key, 1);
        if (Worn != 0 && MayWear(Worn))
        {
            PlayerPrefs.Save();
            return;
        }
        Wear(id);
    }
}
