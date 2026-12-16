// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Shipped-build additions to ModMenuAccess: the moderators' menu.
// A moderator is an account the server has given the "Moderator" item (it comes in with the rest of
// the account's items, ModMenuAccess.Adopt), or an owner account the server granted ("ModMenu").
// Nothing here is on by default: without that server data nobody is a moderator, the moderators'
// stand is never built and the moderator menu never attaches.
using System;
using UnityEngine;

public static partial class ModMenuAccess
{
    public const string ModeratorItem = "Moderator";

    // Whether the server says this account is a moderator.
    public static bool HasModerator { get; private set; }

    // A moderator, or an owner the server granted (never the editor or a name on its own).
    public static bool IsModerator
    {
        get { return HasModerator || Granted || ServerStaff || ServerAdmin; }
    }

    private static bool ModeratorHere
    {
        get { return IsModerator; }
    }

    // Once the account's menus are known: punching back as it was, while the punch menu is worn
    // and works here (off when the account doesn't own it).
    private static void RestorePunching()
    {
        if (!GillaMenuPunching.Owned || (Worn(PunchItem) && !OffHere(ModMenu.Kind.Punch)))
        {
            GillaMenuPunching.Restore();
        }
    }

    private static void AdoptModerator(string[] owned)
    {
        bool moderator = Has(owned, ModeratorItem);
        if (moderator == HasModerator)
        {
            return;
        }
        HasModerator = moderator;
        Debug.Log("[ModMenu] the server says your account " + (moderator ? "is" : "is no longer") + " a moderator");
        ModMenu.AttachIfOwner();      // the menu, the moderators' stand and the title follow
    }
}
