// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's MonsterPlayer statics that other scripts ask (rebuilt from its metadata: no method
// bodies survived):
//  - Fingertip: your monster's index fingertip (its avatar's), for what you press with it.
//  - InSpawnRoom / InShop / NoPunchingAt: the lobby's calm places. The spawn room is the base's box (the
//    same box dynamite won't go off in: GillaDynamite.NoBlast, round BaseSpawn); the shop is the
//    boombox's shop boxes and the shop's rooms (GillaBoombox.InShopArea, ShopRooms).
//  - FistsOffInSpawn / FistsOffInShop: whether your fists are off there now. Players' fists are off in
//    the spawn room but in a game's round, a monster lobby or on a monster (as NetworkApe.HarmsInBase,
//    which refuses such hits from others); an ape's shoves are off in the shop (NetworkApe.ShoveInShop).
//  - SandboxLets: whether a hit on that ape may land at all (the sandbox's safe places, the spawn room),
//    checked where you touch someone (CanTouch), so what you see is what everyone else takes.
using UnityEngine;

public partial class MonsterPlayer
{
    // Your monster's index fingertip (false as an ape, or a hand that's a tool).
    public static bool Fingertip(bool right, out Vector3 tip)
    {
        tip = Vector3.zero;
        return Local != null && Local.worn != null && Local.worn.Fingertip(right, out tip);
    }

    // In the base's spawn room.
    public static bool InSpawnRoom(Vector3 at)
    {
        return GillaDynamite.InSpawn(at);
    }

    // In the shop.
    public static bool InShop(Vector3 at)
    {
        return GillaBoombox.InShopArea(at) || ShopRooms.Holds(at);
    }

    // Whether harm reaches you in the spawn room (a game's round, a monster lobby, a monster: it does).
    private static bool YouHarmInBase
    {
        get
        {
            NetworkApe you = NetworkApe.Local;
            if (you != null) return you.HarmsInBase;
            return IsMonster;
        }
    }

    // Your fists are off in the spawn room now.
    public static bool FistsOffInSpawn
    {
        get { return !YouHarmInBase; }
    }

    // Your shoves are off in the shop now (a monster's swings are punches, not shoves).
    public static bool FistsOffInShop
    {
        get { return !IsMonster; }
    }

    // Whether your fists are off at that point.
    public static bool NoPunchingAt(Vector3 at)
    {
        return (FistsOffInSpawn && InSpawnRoom(at)) || (FistsOffInShop && MenuShoves && InShop(at));
    }

    // Someone (another monster player) has that ape in their hand: drawn there on every screen.
    private static bool InAnothersHand(NetworkApe a)
    {
        GillaHeldApe drawn = a != null ? a.Drawn : null;
        return drawn != null && drawn.InHand;
    }

    // How far your hands have been pulled apart since they took hold (drawn: the hands as drawn, from
    // drawnFrom apart; really: the controllers, from reallyFrom apart): whichever's gone further.
    private float Pulled(float drawnFrom, float reallyFrom)
    {
        float apart = (leftFollower.position - rightFollower.position).magnitude - drawnFrom;
        float really = ReallyApart - reallyFrom;
        return Mathf.Max(apart, really);
    }

    // Whether a hit of yours may land on that ape where you both are: the sandbox only lets players hurt
    // each other in its PvP area (GillaSandbox.MayHurt), and nobody's hurt in the spawn room but by or as
    // one harm reaches there (NetworkApe's BaseHarm refuses the rest).
    internal static bool SandboxLets(NetworkApe a)
    {
        if (a == null) return false;
        Vector3 theirs = a.head != null ? a.head.position : a.transform.position;
        Vector3 mine = theirs;
        if (Local != null && Local.head != null) mine = Local.head.position;
        else if (NetworkApe.Local != null && NetworkApe.Local.head != null) mine = NetworkApe.Local.head.position;
        if (!GillaSandbox.MayHurt(mine, theirs, 0f)) return false;
        if (YouHarmInBase || a.HarmsInBase) return true;
        return !InSpawnRoom(mine) && !InSpawnRoom(theirs);
    }
}
