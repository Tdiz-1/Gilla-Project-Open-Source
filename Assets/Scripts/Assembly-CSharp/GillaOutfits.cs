// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (GillaOutfits.c.txt), not the original source.
// Saved outfits: what you wear (cosmetics by name), your fur colour code and your name-tag title, kept on this
// device (PlayerPrefs "Gilla.Outfits", JSON), up to 8, so a whole look goes back on with one press.
// The build is obfuscated: the readable names (IsOn, At, Count, Save, Wear, ...) are only names there and
// the real bodies carry random names (PoolCuePhase, KeepBlur, LampTable, PushRig, MeasureGrip, ...). Both are here:
// the build names hold the bodies, the readable ones forward to them for the project's callers.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaOutfits
{
    // RECOVERY: kept for project callers (not in build) - the build hard-codes 8.
    public const int Most = 8;

    // The saved outfits, read once.
    private static List<Outfit> rowPlane;

    [Serializable]
    public class Outfit
    {
        public string[] names = new string[0];
        public int colour = -1;
        public int title;
    }

    [Serializable]
    private class Kept
    {
        public Outfit[] outfits;
    }

    // ---- the build's bodies ----

    // Whether outfit "rows" is what you wear now (every slot, and the colour if it keeps one).
    public static bool PoolCuePhase(int rows)
    {
        Outfit o = KeepBlur(rows);
        if (o == null)
        {
            return false;
        }
        byte[] ids = DrawTablePad(o);
        for (int s = 0; s != 9; s++)
        {
            if (ids[s] != Cosmetics.In((CosmeticSlot)s))
            {
                return false;
            }
        }
        if (o.colour < 0)
        {
            return true;
        }
        return o.colour == GillaComputer.CodeNow;
    }

    // Stores the outfits.
    private static void NudgeCube()
    {
        Kept kept = new Kept();
        kept.outfits = ShowBeam().ToArray();
        PlayerPrefs.SetString("Gilla.Outfits", JsonUtility.ToJson(kept));
        PlayerPrefs.Save();
    }

    // Saves what you wear now as a new outfit. False when all 8 are taken.
    public static bool PushRig()
    {
        List<Outfit> all = ShowBeam();
        int had = all.Count;
        if (had > 7)
        {
            return false;
        }
        all.Add(HoldTimer());
        NudgeCube();
        return had < 8;
    }

    // Puts outfit "line" on: its cosmetics (slots it has nothing in come off), colour and title.
    public static void MeasureGrip(int line)
    {
        Outfit o = KeepBlur(line);
        if (o == null)
        {
            return;
        }
        byte[] ids = DrawTablePad(o);
        for (int s = 0; s != 9; s++)
        {
            byte id = ids[s];
            if (id != 0)
            {
                Cosmetics.Wear(id);
            }
            else if (Cosmetics.In((CosmeticSlot)s) != 0)
            {
                Cosmetics.TakeOff((CosmeticSlot)s);
            }
        }
        if (o.colour >= 0)
        {
            if (GillaAnonymous.On)
            {
                // Anonymous: the colour is only shown, not saved.
                GillaComputer.Disguise(o.colour);
            }
            else if (o.colour != GillaComputer.CodeNow)
            {
                GillaComputer.Adopt(o.colour);
                GillaCloud.PoseSize();
            }
        }
        if (NameTitles.MayWear(o.title) || o.title == 0)
        {
            NameTitles.Wear(o.title);
        }
    }

    public static Outfit KeepBlur(int gap)
    {
        if (gap < 0)
        {
            return null;
        }
        List<Outfit> all = ShowBeam();
        if (all.Count <= gap)
        {
            return null;
        }
        return rowPlane[gap];
    }

    public static void FillGridBeam(int beat)
    {
        if (beat < 0)
        {
            return;
        }
        List<Outfit> all = ShowBeam();
        if (all.Count <= beat)
        {
            return;
        }
        rowPlane.RemoveAt(beat);
        NudgeCube();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        rowPlane = null;
    }

    // The outfit's cosmetics you own, one per slot (index = slot, 0 for none).
    public static byte[] DrawTablePad(Outfit line)
    {
        byte[] ids = new byte[9];
        string[] names = line.names;
        for (int i = 0; i < names.Length; i++)
        {
            byte id = CosmeticCatalog.IdOf(names[i]);
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null)
            {
                continue;
            }
            if (!Coins.PruneNode(id))
            {
                continue;
            }
            ids[(int)e.slot] = id;
        }
        return ids;
    }

    // RECOVERY: unsure — the slot order comes from an initialised array in the build's metadata that couldn't be
    // located; (Skin, Back, Face, Mouth, Body, Toy, Hands, Eyes, Head) is the 9-slot ordering found in the field
    // data near it. The other candidate seen was (Head, Hands, Eyes, Skin, Face, Back, Body, Toy, Mouth).
    private static readonly CosmeticSlot[] ShownFirst = new CosmeticSlot[]
    {
        CosmeticSlot.Skin, CosmeticSlot.Back, CosmeticSlot.Face, CosmeticSlot.Mouth, CosmeticSlot.Body,
        CosmeticSlot.Toy, CosmeticSlot.Hands, CosmeticSlot.Eyes, CosmeticSlot.Head,
    };

    // The cosmetic to show for an outfit (on its button): the first it has, in ShownFirst's order. 0 for none.
    public static byte LinkSeat(Outfit line)
    {
        byte[] ids = DrawTablePad(line);
        CosmeticSlot[] order = (CosmeticSlot[])ShownFirst.Clone();
        for (int k = 0; k < order.Length; k++)
        {
            byte id = ids[(int)order[k]];
            if (id != 0)
            {
                return id;
            }
        }
        return 0;
    }

    // The saved outfits (read from PlayerPrefs the first time).
    private static List<Outfit> ShowBeam()
    {
        if (rowPlane != null)
        {
            return rowPlane;
        }
        rowPlane = new List<Outfit>();
        Kept kept = JsonUtility.FromJson<Kept>(PlayerPrefs.GetString("Gilla.Outfits", "{}"));
        if (kept != null && kept.outfits != null)
        {
            for (int i = 0; i < kept.outfits.Length; i++)
            {
                Outfit o = kept.outfits[i];
                if (o == null || o.names == null)
                {
                    continue;
                }
                if (rowPlane.Count > 7)
                {
                    continue;
                }
                rowPlane.Add(o);
            }
        }
        return rowPlane;
    }

    public static int LampTable
    {
        get { return ShowBeam().Count; }
    }

    // What you wear now, as an outfit.
    private static Outfit HoldTimer()
    {
        List<string> names = new List<string>();
        for (int s = 0; s != 9; s++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(Cosmetics.In((CosmeticSlot)s));
            if (e != null)
            {
                names.Add(e.name);
            }
        }
        Outfit o = new Outfit();
        o.names = names.ToArray();
        o.colour = GillaComputer.CodeNow;
        o.title = NameTitles.Worn;
        return o;
    }

    // ---- Readable name, kept for project callers ----

    public static int Count
    {
        get { return LampTable; }
    }

    public static Outfit At(int i)
    {
        return KeepBlur(i);
    }

    public static bool Save()
    {
        return PushRig();
    }

    public static void Delete(int i)
    {
        FillGridBeam(i);
    }

    public static void Wear(int i)
    {
        MeasureGrip(i);
    }

    public static bool IsOn(int i)
    {
        return PoolCuePhase(i);
    }

    // The outfit's cosmetics you can wear, in slot order (no empty slots).
    public static List<byte> IdsOf(Outfit o)
    {
        List<byte> ids = new List<byte>();
        if (o == null || o.names == null)
        {
            return ids;
        }
        byte[] bySlot = DrawTablePad(o);
        for (int s = 0; s < bySlot.Length; s++)
        {
            if (bySlot[s] != 0)
            {
                ids.Add(bySlot[s]);
            }
        }
        return ids;
    }

    public static byte FaceOf(Outfit o)
    {
        return o == null ? (byte)0 : LinkSeat(o);
    }
}
