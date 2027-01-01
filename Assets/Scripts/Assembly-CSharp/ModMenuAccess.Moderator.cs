// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// ModMenuAccess: the moderator's menu. A moderator is an account whose owned list (the server's account answer) has
// the "Moderator" item; the owner (RowRing) is a moderator too. The owner adds a moderator by giving that account the
// "Moderator" item; with no server answering, by listing its PlayFab id in ModeratorIds below.
public static partial class ModMenuAccess
{
    // RECOVERY: kept for project callers (not in build): the item name the build writes inline.
    public const string ModeratorItem = "Moderator";

    // The server's list has "Moderator" (NudgeDial).
    public static bool LeanZone { get; private set; }

    // IsModerator: a moderator, or the owner.
    // RECOVERY: unsure — ListedModerator (ModeratorIds / the project's server staff list) added, see SlotShape.
    public static bool TileSpark
    {
        get { return LeanZone || RowRing || ListedModerator; }
    }

    // ModeratorHere: the moderator's menu is had.
    // RECOVERY: unsure — the build's is LeanZone alone; ListedModerator added for a title with no server answering.
    private static bool SlotShape
    {
        get { return LeanZone || ListedModerator; }
    }

    // RECOVERY: kept for project callers (not in build). Moderators' PlayFab ids, for when no server answers with an
    // owned list. The owner adds a moderator here (or, with the server, by giving the account the "Moderator" item).
    public static readonly string[] ModeratorIds = new string[0];

    // This account is a listed moderator: its PlayFab id in ModeratorIds, or the server's staff list says staff.
    public static bool ListedModerator
    {
        get { return ServerStaff || Lists(ModeratorIds, MyId); }
    }

    // A PlayFab id listed as a moderator (another player's too).
    public static bool ListsModerator(string playFabId)
    {
        return Lists(ModeratorIds, playFabId);
    }

    public static bool HasModerator { get { return LeanZone; } }
    public static bool IsModerator { get { return TileSpark; } }
}
