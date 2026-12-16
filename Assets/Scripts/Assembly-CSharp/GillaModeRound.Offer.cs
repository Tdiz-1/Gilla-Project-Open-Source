// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The maps on offer, after the shipped build's members (Offered, OfferedNow, OnOfferNow, OfferHunt,
// EveryMapForTest; no method bodies survived): each map vote offers three of the four maps, drawn at random,
// on the first three vote panels; the fourth panel shows the modes, to be picked after the map.
// The draw is GillaRoundCheck's repeatable roll, seeded by the room's name and the hunt it's for, so every
// player in the room sees the same three maps on the same panels without anything sent for it, and the
// round's state authority only takes votes for (and only plays) a map on offer; GillaRoundCheck checks
// the hunt's map was one of them.
using System;
using UnityEngine;

public partial class GillaModeRound
{
    // How many maps a vote offers (one vote panel each; the next panel shows the modes).
    public const int OfferCount = 3;

    // Tests: every map on offer.
    public static bool EveryMapForTest;

    // OfferedNow's last answer, and what it was worked out for.
    private int[] offer;
    private string offerRoom;
    private int offerHunt = -1;
    private int offerMaps = -1;
    private bool offerEvery;

    // The hunt the maps are offered for: the next one while voting, else the one on (or just over), so
    // the panels keep the same maps from the vote till the next vote.
    public int OfferHunt
    {
        get
        {
            if (!Live) return 0;
            return Phase == Vote ? Round + 1 : Round;
        }
    }

    // The maps offered for a hunt in a room, out of maps (in the order the panels show them): OfferCount
    // of them drawn by the room's repeatable roll, or every map when there are no more than that.
    public static int[] Offered(string room, int hunt, int maps)
    {
        if (maps <= 0) return new int[0];
        int[] all = new int[maps];
        for (int i = 0; i < maps; i++) all[i] = i;
        if (EveryMapForTest || maps <= OfferCount) return all;
        Func<double> roll = GillaRoundCheck.Roll(room, hunt, "maps");
        for (int i = 0; i < OfferCount; i++)
        {
            int j = i + GillaRoundCheck.Index(maps - i, roll);
            int t = all[i];
            all[i] = all[j];
            all[j] = t;
        }
        int[] picked = new int[OfferCount];
        Array.Copy(all, picked, OfferCount);
        return picked;
    }

    // The maps on offer now (kept till the room, the hunt or the maps change: asked every frame).
    public int[] OfferedNow
    {
        get
        {
            string room = GillaRoundCheck.RoomOf(Runner);
            int hunt = OfferHunt;
            int maps = MapsHere;
            if (offer == null || hunt != offerHunt || maps != offerMaps || offerEvery != EveryMapForTest || !string.Equals(room, offerRoom))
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

    // Whether map may be voted for (or is played) now: one on offer; while voting, also the one the server
    // panel set; after, the one being played.
    public bool OnOfferNow(int map)
    {
        if (map < 0 || map >= Maps || !Live) return false;
        if (Array.IndexOf(OfferedNow, map) >= 0) return true;
        return Phase == Vote ? map == PanelMapNow : map == Map;
    }
}
