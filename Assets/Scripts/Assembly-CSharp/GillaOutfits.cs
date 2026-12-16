// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Saved outfits: what you wear (cosmetics by name), your fur colour code and your name-tag title,
// kept on this device so a whole look goes back on with one press. Wearing one goes through the
// same calls the cosmetics terminal and the computer use, so it reaches your ape, the room and
// your PlayFab profile (GillaCloud.ProfileChanged) the usual way. Cosmetics you no longer own are
// skipped.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaOutfits
{
    public const int Most = 6;
    private const string Key = "Gilla.Outfits";

    private static List<Outfit> saved;

    [Serializable]
    public class Outfit
    {
        public List<string> names = new List<string>();
        public int colour = -1;
        public int title;
    }

    [Serializable]
    private class Kept
    {
        public List<Outfit> outfits = new List<Outfit>();
    }

    public static int Count { get { return Load().Count; } }

    public static Outfit At(int i)
    {
        List<Outfit> all = Load();
        if (i < 0 || i >= all.Count) return null;
        return all[i];
    }

    // Saves what you wear now as a new outfit. False when there's no room or it's saved already.
    public static bool Save()
    {
        List<Outfit> all = Load();
        if (all.Count >= Most) return false;
        Outfit now = Now();
        for (int i = 0; i < all.Count; i++)
        {
            if (Same(all[i], now)) return false;
        }
        all.Add(now);
        Store();
        return true;
    }

    public static void Delete(int i)
    {
        List<Outfit> all = Load();
        if (i < 0 || i >= all.Count) return;
        all.RemoveAt(i);
        Store();
    }

    public static void Wear(int i)
    {
        Outfit o = At(i);
        if (o == null) return;
        List<byte> ids = IdsOf(o);
        bool[] filled = new bool[Cosmetics.Slots];
        for (int k = 0; k < ids.Count; k++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[k]);
            if (e == null) continue;
            Cosmetics.Wear(ids[k]);
            filled[(int)e.slot] = true;
        }
        for (int s = 0; s < Cosmetics.Slots; s++)
        {
            if (!filled[s] && Cosmetics.In((CosmeticSlot)s) != 0) Cosmetics.TakeOff((CosmeticSlot)s);
        }
        if (o.colour >= 0 && o.colour <= 999 && o.colour != GillaComputer.SavedCode)
        {
            GillaComputer.Adopt(o.colour);
        }
        if (NameTitles.MayWear(o.title)) NameTitles.Wear(o.title);
        GillaCloud.ProfileChanged();
    }

    public static bool IsOn(int i)
    {
        Outfit o = At(i);
        return o != null && Same(o, Now());
    }

    // The outfit's cosmetics you can wear: owned, known, one a slot.
    public static List<byte> IdsOf(Outfit o)
    {
        List<byte> ids = new List<byte>();
        if (o == null || o.names == null) return ids;
        bool[] taken = new bool[Cosmetics.Slots];
        for (int i = 0; i < o.names.Count; i++)
        {
            byte id = CosmeticCatalog.IdOf(o.names[i]);
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (id == 0 || e == null || !string.IsNullOrEmpty(e.wornWith)) continue;
            if (!Coins.Owns(id)) continue;
            int slot = (int)e.slot;
            if (slot < 0 || slot >= taken.Length || taken[slot]) continue;
            taken[slot] = true;
            ids.Add(id);
        }
        return ids;
    }

    // What the outfit has on the face (for drawing it on a button), 0 for nothing.
    public static byte FaceOf(Outfit o)
    {
        List<byte> ids = IdsOf(o);
        for (int i = 0; i < ids.Count; i++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
            if (e != null && e.slot == CosmeticSlot.Face) return ids[i];
        }
        return 0;
    }

    private static Outfit Now()
    {
        Outfit o = new Outfit();
        for (int s = 0; s < Cosmetics.Slots; s++)
        {
            byte id = Cosmetics.In((CosmeticSlot)s);
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (id != 0 && e != null) o.names.Add(e.name);
        }
        o.colour = GillaComputer.SavedCode;
        o.title = NameTitles.Worn;
        return o;
    }

    private static bool Same(Outfit a, Outfit b)
    {
        if (a == null || b == null) return false;
        if (a.colour != b.colour || a.title != b.title) return false;
        List<string> x = a.names ?? new List<string>();
        List<string> y = b.names ?? new List<string>();
        if (x.Count != y.Count) return false;
        for (int i = 0; i < x.Count; i++)
        {
            if (!y.Contains(x[i])) return false;
        }
        return true;
    }

    private static List<Outfit> Load()
    {
        if (saved != null) return saved;
        saved = new List<Outfit>();
        string json = PlayerPrefs.GetString(Key, "");
        if (json.Length > 0)
        {
            try
            {
                Kept kept = JsonUtility.FromJson<Kept>(json);
                if (kept != null && kept.outfits != null)
                {
                    for (int i = 0; i < kept.outfits.Count && saved.Count < Most; i++)
                    {
                        if (kept.outfits[i] != null) saved.Add(kept.outfits[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GillaOutfits] saved outfits couldn't be read, starting over: " + e.Message);
            }
        }
        return saved;
    }

    private static void Store()
    {
        Kept kept = new Kept();
        kept.outfits = Load();
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(kept));
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        saved = null;
    }
}
