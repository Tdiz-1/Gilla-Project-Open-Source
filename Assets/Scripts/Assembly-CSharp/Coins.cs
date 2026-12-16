// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System;
using System.Collections.Generic;
using UnityEngine;

public static class Coins
{
    private const string BalanceKey = "Gilla.Coins";
    private const string OwnedKey = "Gilla.Owned";
    private const string BoltsKey = "Gilla.Bolts";
    public const int Starting = 500;
    // Off: nothing is free. (The build defaulted this on until signed in; the test project never gives infinite coins.)
    public static bool Infinite = false;
    private static bool loaded;
    private static int balance;
    private static int bolts;
    private static readonly HashSet<string> owned = new HashSet<string>();

    public static event Action Changed;

    public static int Balance
    {
        get
        {
            Load();
            if (Infinite)
            {
                return int.MaxValue;
            }
            return balance;
        }
    }

    public static string Text
    {
        get
        {
            if (Infinite)
            {
                return "INF";
            }
            return Balance.ToString("N0");
        }
    }

    public static int Bolts
    {
        get
        {
            Load();
            return bolts;
        }
    }

    public static string BoltsText
    {
        get { return Bolts.ToString("N0"); }
    }

    public static void AddBolts(int amount)
    {
        Load();
        bolts = Mathf.Max(bolts + amount, 0);
        Save();
        if (0 < amount)
        {
            if (GillaEconomy.Active) GillaEconomy.AddCurrency(GillaEconomy.BoltCode, amount);
            else GillaCloud.Earned(amount);
        }
    }

    public static void AddBoltsHere(int amount)
    {
        Load();
        bolts = Mathf.Max(bolts + amount, 0);
        Save();
    }

    public static void SpendBolts(int amount, string item)
    {
        Load();
        bolts = Mathf.Max(bolts - amount, 0);
        Save();
        if (GillaEconomy.Active) GillaEconomy.SubtractCurrency(GillaEconomy.BoltCode, amount);
        else GillaCloud.SpentBolts(item);
    }

    public static bool Owns(byte id)
    {
        Load();
        CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
        if (e == null)
        {
            return false;
        }
        if (owned.Contains(e.name) || OwnerHas(e))
        {
            return true;
        }
        if (string.IsNullOrEmpty(e.comesWith))
        {
            return false;
        }
        return owned.Contains(e.comesWith);
    }

    private static bool OwnerHas(CosmeticCatalog.Entry e)
    {
        if (ModMenuAccess.Menu == ModMenu.Kind.Owner)
        {
            CosmeticCatalog catalog = CosmeticCatalog.Get();
            CosmeticCatalog.Bundle[] bundles = catalog.bundles;
            if (bundles != null)
            {
                for (int i = 0; i < bundles.Length; i++)
                {
                    string[] items = bundles[i].items;
                    if (items != null)
                    {
                        if (Array.IndexOf(items, e.name) > -1)
                        {
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    public static bool OwnsName(string name)
    {
        Load();
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }
        return owned.Contains(name);
    }

    public static int PriceOf(CosmeticCatalog.Bundle b)
    {
        if (GillaEconomy.Active)
        {
            // PlayFab charges the catalog's fixed bundle price (no discount for parts already owned).
            return OwnsAll(b) ? 0 : GillaEconomy.BundlePrice(b);
        }
        List<byte> ids = CosmeticCatalog.IdsOf(b);
        int remaining = 0;
        int total = 0;
        foreach (byte id in ids)
        {
            CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
            total += entry.price;
            if (!Owns(id))
            {
                remaining += entry.price;
            }
        }
        if (total < 1)
        {
            return 0;
        }
        if (remaining < 1)
        {
            return 0;
        }
        float f = ((float)remaining * (float)b.price) / (float)total;
        int result = (int)Math.Round((double)f);
        if (result < 2)
        {
            result = 1;
        }
        return result;
    }

    // Whether you own every cosmetic in the bundle (and it has some). The same as checking CosmeticCatalog.IdsOf(b)
    // one by one, without making a list and a delegate each time: the stands ask this every frame.
    public static bool OwnsAll(CosmeticCatalog.Bundle b)
    {
        if (b == null || b.items == null)
        {
            return false;
        }
        int count = 0;
        for (int i = 0; i < b.items.Length; i++)
        {
            byte id = CosmeticCatalog.IdOf(b.items[i]);
            if (id == 0)
            {
                continue;
            }
            count++;
            if (!Owns(id))
            {
                return false;
            }
        }
        return 0 < count;
    }

    public static bool Buy(CosmeticCatalog.Bundle b)
    {
        // out of its season it isn't sold (whoever has it keeps it)
        if (b != null && !CosmeticCatalog.SoldNow(b) && !OwnsAll(b)) return false;
        if (b != null && GillaEconomy.Active)
        {
            return BuyBundleOnPlayFab(b);
        }
        if (b == null || b.realMoney)
        {
            return false;
        }
        Load();
        List<CosmeticCatalog.Entry> list = new List<CosmeticCatalog.Entry>();
        foreach (byte id in CosmeticCatalog.IdsOf(b))
        {
            CosmeticCatalog.Entry item = CosmeticCatalog.Of(id);
            if (item != null && !owned.Contains(item.name))
            {
                list.Add(item);
            }
        }
        if (list.Count != 0)
        {
            int price = PriceOf(b);
            if (Balance < price)
            {
                return false;
            }
            if (!Infinite)
            {
                balance -= price;
            }
            foreach (CosmeticCatalog.Entry entry in list)
            {
                owned.Add(entry.name);
            }
            Save();
            GillaCloud.BoughtBundle(b.name);
        }
        return true;
    }

    public static void EditorGiven(CosmeticCatalog.Bundle b)
    {
        Load();
        if (b == null)
        {
            return;
        }
        if (!string.IsNullOrEmpty(b.sku) && owned.Contains(b.sku))
        {
            return;
        }
        if (OwnsAll(b))
        {
            if (string.IsNullOrEmpty(b.tag))
            {
                return;
            }
            if (owned.Contains(b.tag))
            {
                return;
            }
        }
        foreach (byte id in CosmeticCatalog.IdsOf(b))
        {
            CosmeticCatalog.Entry entry = CosmeticCatalog.Of(id);
            if (entry != null && !owned.Contains(entry.name))
            {
                owned.Add(entry.name);
            }
        }
        if (!string.IsNullOrEmpty(b.tag))
        {
            owned.Add(b.tag);
        }
        if (!string.IsNullOrEmpty(b.sku))
        {
            owned.Add(b.sku);
        }
        balance = b.coins + balance;
        Save();
    }

    // PlayFab economy: the whole bundle at its catalog price. Applied here at once, checked by PlayFab.
    private static bool BuyBundleOnPlayFab(CosmeticCatalog.Bundle b)
    {
        Load();
        if (OwnsAll(b) && (string.IsNullOrEmpty(b.sku) || owned.Contains(b.sku))) return true;
        int price = GillaEconomy.BundlePrice(b);
        if (!GillaEconomy.CanBuy || balance < price) return false;
        balance -= price;
        foreach (byte id in CosmeticCatalog.IdsOf(b))
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e != null) owned.Add(e.name);
        }
        owned.Add(b.name);
        if (!string.IsNullOrEmpty(b.tag)) owned.Add(b.tag);
        if (!string.IsNullOrEmpty(b.sku)) owned.Add(b.sku);
        balance += Mathf.Max(b.coins, 0);
        Save();
        GillaEconomy.Purchase(GillaEconomy.BundleItem(b), price, GillaEconomy.CoinCode, null);
        return true;
    }

    // PlayFab economy: each cosmetic at its own catalog price (PlayFab can't charge a made-up total).
    private static bool BuyOnPlayFab(IEnumerable<byte> ids)
    {
        Load();
        var items = new List<KeyValuePair<string, int>>();
        int total = 0;
        foreach (byte id in ids)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(id);
            if (e == null || owned.Contains(e.name) || items.Exists(x => x.Key == e.name)) continue;
            items.Add(new KeyValuePair<string, int>(e.name, e.price));
            total += e.price;
        }
        if (items.Count == 0) return true;
        if (!GillaEconomy.CanBuy || balance < total) return false;
        balance -= total;
        foreach (var it in items) owned.Add(it.Key);
        Save();
        GillaEconomy.PurchaseAll(items, GillaEconomy.CoinCode, null);
        return true;
    }

    public static bool Buy(IEnumerable<byte> ids, int price = -1)
    {
        if (GillaEconomy.Active)
        {
            return BuyOnPlayFab(ids);
        }
        Load();
        List<CosmeticCatalog.Entry> list = new List<CosmeticCatalog.Entry>();
        int total = 0;
        foreach (byte id in ids)
        {
            CosmeticCatalog.Entry item = CosmeticCatalog.Of(id);
            if (item != null && !owned.Contains(item.name) && !list.Contains(item))
            {
                list.Add(item);
                total += item.price;
            }
        }
        int count = list.Count;
        if (price >= 0 && 0 < count)
        {
            total = price;
        }
        if (count != 0)
        {
            if (Balance < total)
            {
                return list.Count == 0;
            }
            if (!Infinite)
            {
                balance -= total;
            }
            foreach (CosmeticCatalog.Entry entry in list)
            {
                owned.Add(entry.name);
            }
            Save();
            List<string> names = list.ConvertAll(x => x.name);
            GillaCloud.Bought(names);
        }
        return true;
    }

    public static void Add(int amount)
    {
        Load();
        balance = Mathf.Max(balance + amount, 0);
        Save();
        if (GillaEconomy.Active && amount > 0) GillaEconomy.AddCurrency(GillaEconomy.CoinCode, amount);
    }

    public static void Adopt(int coins, string[] names, int boltCount = -1)
    {
        Load();
        balance = Mathf.Max(coins, 0);
        if (-1 < boltCount)
        {
            bolts = boltCount;
        }
        owned.Clear();
        if (names != null)
        {
            owned.UnionWith(names);
        }
        Save();
    }

    private static void Load()
    {
        if (loaded)
        {
            return;
        }
        loaded = true;
        balance = PlayerPrefs.GetInt(BalanceKey, Starting);
        bolts = PlayerPrefs.GetInt(BoltsKey, 0);
        string saved = PlayerPrefs.GetString(OwnedKey, "");
        string[] parts = saved.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (0 < part.Length)
            {
                owned.Add(part);
            }
        }
    }

    private static void Save()
    {
        PlayerPrefs.SetInt(BalanceKey, balance);
        PlayerPrefs.SetInt(BoltsKey, bolts);
        PlayerPrefs.SetString(OwnedKey, string.Join(",", owned));
        PlayerPrefs.Save();
        if (Changed != null)
        {
            Changed();
        }
    }
}
