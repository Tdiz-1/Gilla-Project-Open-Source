// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64), not the original source.
// The maps on offer: with four or more maps a vote offers three of them, the rest dropped one at a time by
// a repeatable roll seeded by the room's name and the hunt it's for, so every player in the
// room sees the same maps without anything sent for it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class GillaModeRound
{
    // RECOVERY: kept for project callers (not in build): how many maps a vote offers.
    public const int OfferCount = 3;

    // Tests: every map on offer.
    public static bool EveryMapForTest;

    // OfferedNow's last answer, and what it was worked out for.
    private int[] offer;
    private string offerRoom;
    private int offerHunt;
    private int offerMaps;
    private bool offerEvery;

    // The hunt the maps are offered for: the one on (or just over), else the next.
    public int OfferHunt
    {
        get
        {
            if (Phase == Hunt || Phase == Over)
            {
                return Round;
            }
            return Round + 1;
        }
    }

    // The maps offered for a hunt in a room, out of maps (at most five).
    public static int[] Offered(string room, int hunt, int maps)
    {
        int n = Mathf.Max(0, Mathf.Min(maps, 5));
        List<int> list = Enumerable.Range(0, n).ToList();
        if (n < 4 || EveryMapForTest)
        {
            return list.ToArray();
        }
        Func<double> roll = SeededRoll(room ?? "", hunt, "maps");
        while (list.Count > 3)
        {
            list.RemoveAt(SeededIndex(list.Count, roll));
        }
        return list.ToArray();
    }

    // How many maps the vote has (GillaMapVote's, at most five).
    public static int MapsHere
    {
        get
        {
            GillaMapVote vote = GillaMapVote.Instance;
            if (vote != null && vote.maps != null && vote.maps.Length != 0)
            {
                return Mathf.Min(vote.maps.Length, 5);
            }
            return 5;
        }
    }

    // The maps on offer now (kept till the room, the hunt or the maps change: asked every frame).
    public int[] OfferedNow
    {
        get
        {
            string room = RoomName(Runner);
            int hunt = OfferHunt;
            int maps = MapsHere;
            if (offer == null || hunt != offerHunt || maps != offerMaps || offerEvery != EveryMapForTest || room != offerRoom)
            {
                offer = Offered(room, hunt, maps);
                offerRoom = room;
                offerHunt = hunt;
                offerMaps = maps;
                offerEvery = EveryMapForTest;
            }
            return offer;
        }
    }

    public bool OnOfferNow(int map)
    {
        return Array.IndexOf(OfferedNow, map) >= 0;
    }
}
