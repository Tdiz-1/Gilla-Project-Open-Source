// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The owner menu's door buttons (ModMenu's admin DOORS page, owners and admins only): every door shut, or
// every door put back as the map has it. Each is one change of the doors' shared state (a newer version:
// everyone takes it, GillaDoor.Net); the doors show it themselves (one that's no longer knocked off its
// frame comes back in, BackIn, and slides shut).
using UnityEngine;

public partial class GillaDoor
{
    private static int PriedBit(int index)
    {
        return index + PriedShift < 32 ? 1 << (index + PriedShift) : 0;
    }

    private static int BlownBit(int index)
    {
        return index <= 7 ? 1 << (index + BlownShift) : 0;
    }

    // Every open door shut: not one knocked off its frame, one still moving, or one a monster's standing in
    // (as pressing it wouldn't). How many.
    public static int CloseAll()
    {
        int n = 0;
        bool mode = false;
        bool baseDoors = false;
        foreach (GillaDoor d in doors)
        {
            if (d == null || d.Blown || !d.IsOpen || d.IsMoving || d.MonsterInDoorway())
            {
                continue;
            }
            if (d.modeMap)
            {
                ModeShut |= 1 << d.index;
                mode = true;
            }
            else
            {
                Mask &= ~((1 << d.index) | PriedBit(d.index));
                baseDoors = true;
            }
            n++;
        }
        if (mode) ModeChanged();
        if (baseDoors) Changed();
        return n;
    }

    // Every door put back (the user: "resets the broken down doors by the monster and closes them"): those
    // knocked off their frames (a monster's punches, a blast) back in, the punches they'd taken forgotten,
    // pried ones no longer pried, and all of them shut; one a monster's standing in is put back but left
    // open, so it doesn't come down on it. How many it changed.
    public static int ResetAll()
    {
        int n = 0;
        int modeShut = ModeShut;
        int mask = Mask;
        foreach (GillaDoor d in doors)
        {
            if (d == null)
            {
                continue;
            }
            bool inDoorway = d.MonsterInDoorway();
            if (d.Blown || (d.IsOpen && !inDoorway) || d.punches > 0)
            {
                n++;
            }
            if (d.modeMap)
            {
                d.punches = 0;
                d.shakeFrom = -1f;
                d.knockWay = Vector3.zero;
                if (!inDoorway) modeShut |= 1 << d.index;
            }
            else
            {
                int bits = PriedBit(d.index) | BlownBit(d.index);
                if (!inDoorway) bits |= 1 << d.index;
                mask &= ~bits;
            }
        }
        if (ModeBroken != 0 || modeShut != ModeShut)
        {
            ModeBroken = 0;
            ModeShut = modeShut;
            ModeChanged();
        }
        if (mask != Mask)
        {
            Mask = mask;
            Changed();
        }
        return n;
    }
}
