// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Test-project PlayFab economy (not in the shipped game). Switch: Assets/Resources/GillaEconomySettings.asset.
//
// With it on, the player's PlayFab account is the truth: coins and bolts are PlayFab virtual currencies, owned
// cosmetics / bundles / mod-menu add-ons are PlayFab inventory items, and buying uses PlayFab's PurchaseItem at the
// catalog's price (legacy economy). Meta's store and SKUs are not used, the old CloudScript isn't called, and
// nothing is free (Coins.Infinite stays off). Coins keeps a local copy so the game's screens update at once:
// purchases are applied straight away and checked by PlayFab; if PlayFab refuses, the next sync puts it back.
//
// PlayFab title setup this needs (see PlayFab/README.md next to the exported catalog):
//   currencies CO (coins, initial deposit 500) and BO (bolts), the catalog "Cosmetics" imported from
//   PlayFab/GillaCatalog_Cosmetics.json, and API Features > "Allow client to add/subtract virtual currency" for
//   earning coins/bolts in play and spending bolts in the bolt shop.
//
// Economy v2 (GillaEconomy.V2.cs): PlayFab doesn't let titles made after Nov 1 2026 use the legacy economy. With
// Settings.economy on Auto, the first legacy refusal switches this session to Economy v2 (the same item ids, as the
// catalog items' Friendly IDs), and everything below goes there instead.
using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public static partial class GillaEconomy
{
    private static GillaEconomySettings settings;
    private static bool syncing;
    private static bool warnedCatalog;   // said once: items in the account from another catalog
    private static bool syncAgain;
    private static int pending;
    private static float nextSync;
    private static Runner runner;

    public static GillaEconomySettings Settings
    {
        get
        {
            if (settings == null)
            {
                settings = Resources.Load<GillaEconomySettings>("GillaEconomySettings");
                if (settings == null) settings = ScriptableObject.CreateInstance<GillaEconomySettings>();
            }
            return settings;
        }
    }

    public static bool Active { get { return Settings.usePlayFabEconomy; } }
    public static string CoinCode { get { return Settings.coinCurrency; } }
    public static string BoltCode { get { return Settings.boltCurrency; } }
    /// <summary>The inventory has been read from PlayFab at least once this session.</summary>
    public static bool Synced { get; private set; }
    public static bool SignedIn { get { return PlayFabClientAPI.IsClientLoggedIn(); } }
    /// <summary>Purchases need a signed-in, synced account: there's no buying offline.</summary>
    public static bool CanBuy { get { return Active && SignedIn && Synced; } }
    public static string LastError { get; private set; } = "";
    public static event Action Refused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        settings = null;
        syncing = false;
        syncAgain = false;
        pending = 0;
        nextSync = 0f;
        runner = null;
        Synced = false;
        LastError = "";
        Owned = new string[0];
        ForgetV2();
    }

    /// <summary>GillaCloud calls this once PlayFab sign-in succeeds.</summary>
    public static void OnSignedIn()
    {
        if (!Active) return;
        if (runner == null)
        {
            var go = new GameObject("GillaEconomy");
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }
        ForgetOtherAccount();
        Sync();
    }

    // The coins and items kept on the headset belong to the account (and title) they were read from: signed in to
    // another one, they're dropped until this one's are read, so nothing shows that this account doesn't own.
    private const string AccountKey = "Gilla.Economy.Account";

    private static void ForgetOtherAccount()
    {
        string title = PlayFabSettings.staticSettings != null ? PlayFabSettings.staticSettings.TitleId : "";
        string player = PlayFabSettings.staticPlayer != null ? PlayFabSettings.staticPlayer.PlayFabId : "";
        if (string.IsNullOrEmpty(player)) return;
        string who = title + "/" + player;
        string was = PlayerPrefs.GetString(AccountKey, "");
        if (was == who) return;
        if (!string.IsNullOrEmpty(was)) Debug.Log("[GillaEconomy] signed in to another account than last time: its coins and items are read afresh");
        Coins.Adopt(0, new string[0], 0);
        Synced = false;
        PlayerPrefs.SetString(AccountKey, who);
        PlayerPrefs.Save();
    }

    /// <summary>Reads balances and inventory from PlayFab into Coins / ModMenuAccess / NameTitles.</summary>
    public static void Sync()
    {
        if (!Active || !SignedIn) return;
        if (syncing) { syncAgain = true; return; }
        syncing = true;
        nextSync = Time.unscaledTime + Mathf.Max(10f, Settings.resyncEvery);
        if (UseV2) { SyncV2(); return; }
        PlayFabClientAPI.GetUserInventory(new GetUserInventoryRequest(), result =>
        {
            syncing = false;
            if (pending > 0) syncAgain = true;      // a purchase is still on its way: read again afterwards
            else Adopt(result);
            if (syncAgain) { syncAgain = false; Sync(); }
        }, error =>
        {
            if (TryV2Instead(error)) { SyncV2(); return; }   // still syncing, now from Economy v2
            syncing = false;
            Warn("couldn't read the account's coins and items", error);
        });
    }

    private static void Adopt(GetUserInventoryResult result)
    {
        int coins = Amount(result.VirtualCurrency, CoinCode);
        int bolts = Amount(result.VirtualCurrency, BoltCode);
        var names = new HashSet<string>();
        int elsewhere = 0;
        string otherCatalog = null;
        if (result.Inventory != null)
        {
            foreach (ItemInstance item in result.Inventory)
            {
                if (item == null || string.IsNullOrEmpty(item.ItemId)) continue;
                if (!string.IsNullOrEmpty(item.CatalogVersion) && item.CatalogVersion != Settings.catalogVersion)
                {
                    elsewhere++;
                    if (otherCatalog == null) otherCatalog = item.CatalogVersion;
                    continue;
                }
                names.Add(item.ItemId);
            }
        }
        // Items from another catalog don't count (and the shop buys from this one), so say why they're missing.
        if (elsewhere > 0 && !warnedCatalog)
        {
            warnedCatalog = true;
            Debug.LogWarning("[GillaEconomy] " + elsewhere + " item(s) in this account are from the catalog '" + otherCatalog
                + "', but the game reads the catalog '" + Settings.catalogVersion + "', so they don't count as owned. Name your PlayFab catalog '"
                + Settings.catalogVersion + "' (Economy (Legacy) > Catalogs) and grant from it, or set catalogVersion in Assets/Resources/GillaEconomySettings.asset.");
        }
        AdoptOwned(coins, bolts, names);
    }

    /// <summary>The names the account owns, as last read (with the bundles' old store add-ons).</summary>
    public static string[] Owned { get; private set; } = new string[0];

    // What was read from either economy: the coins, the bolts and the item ids owned.
    private static void AdoptOwned(int coins, int bolts, HashSet<string> names)
    {
        // A bundle bought here also counts as its old store add-on (the game checks Coins.OwnsName(sku)).
        for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
        {
            CosmeticCatalog.Bundle b = CosmeticCatalog.BundleAt(i);
            if (b != null && names.Contains(b.name) && !string.IsNullOrEmpty(b.sku)) names.Add(b.sku);
        }
        string[] owned = new string[names.Count];
        names.CopyTo(owned);
        Owned = owned;
        Coins.Adopt(coins, owned, bolts);
        ModMenuAccess.Adopt(owned);
        NameTitles.Adopt(owned);
        MonsterChoice.Adopt(owned);
        Synced = true;
        Cosmetics.TakeOffUnowned();
        GillaCloud.PublishIfChanged(owned);   // the server publishes it for other players to check
    }

    private static int Amount(Dictionary<string, int> currencies, string code)
    {
        int v;
        return currencies != null && currencies.TryGetValue(code, out v) ? Mathf.Max(v, 0) : 0;
    }

    // ------------------------------------------------------------------ prices

    /// <summary>The catalog price of a bundle in coins (what PlayFab charges).</summary>
    public static int BundlePrice(CosmeticCatalog.Bundle b)
    {
        if (b == null) return 0;
        if (b.realMoney && !string.IsNullOrEmpty(b.sku))
        {
            int coins = GillaPurchases.CoinPrice(b.sku);
            if (coins > 0) return coins;
        }
        return Mathf.Max(b.price, 0);
    }

    /// <summary>PlayFab item id of a bundle (its name).</summary>
    public static string BundleItem(CosmeticCatalog.Bundle b) { return b.name; }

    // ------------------------------------------------------------------ buying

    /// <summary>Buys one catalog item with a virtual currency at its catalog price.</summary>
    public static void Purchase(string itemId, int price, string currency, Action<bool> done)
    {
        if (!CanBuy)
        {
            LastError = SignedIn ? "your account hasn't loaded yet" : "not signed in to PlayFab";
            Debug.LogWarning("[GillaEconomy] can't buy " + itemId + ": " + LastError);
            if (done != null) done(false);
            return;
        }
        if (UseV2)
        {
            PurchaseV2(itemId, price, currency, done);
            return;
        }
        pending++;
        var request = new PurchaseItemRequest
        {
            CatalogVersion = Settings.catalogVersion,
            ItemId = itemId,
            Price = price,
            VirtualCurrency = currency,
        };
        PlayFabClientAPI.PurchaseItem(request, result =>
        {
            pending--;
            Debug.Log("[GillaEconomy] bought " + itemId + " for " + price + " " + currency);
            if (done != null) done(true);
            Sync();
        }, error =>
        {
            pending--;
            Warn("PlayFab refused " + itemId + " (" + price + " " + currency + ")", error);
            if (Refused != null) Refused();
            if (done != null) done(false);
            Sync();      // puts back what was applied locally
        });
    }

    /// <summary>Buys several items one after another; done(true) only if all went through.</summary>
    public static void PurchaseAll(List<KeyValuePair<string, int>> items, string currency, Action<bool> done)
    {
        Next(items, 0, currency, true, done);
    }

    private static void Next(List<KeyValuePair<string, int>> items, int i, string currency, bool allOk, Action<bool> done)
    {
        if (i >= items.Count) { if (done != null) done(allOk); return; }
        Purchase(items[i].Key, items[i].Value, currency, ok => Next(items, i + 1, currency, allOk && ok, done));
    }

    /// <summary>The add-ons and bundles the game used to sell through Meta's store, bought with coins.</summary>
    public static void BuySku(string sku, Action<bool> done)
    {
        CosmeticCatalog.Bundle b = CosmeticCatalog.BundleWithSku(sku);
        if (b != null)
        {
            Purchase(BundleItem(b), BundlePrice(b), CoinCode, done);
            return;
        }
        // A monster from the stands: its catalog item is MonsterChoice.ItemFor(name) ("MonsterRobot"...).
        string monster = MonsterChoice.ForSku(sku);
        if (monster != null)
        {
            string monsterItem = MonsterChoice.ItemFor(monster);
            int monsterPrice = GillaPurchases.CoinPrice(sku);
            if (monsterPrice <= 0 || Coins.Balance < monsterPrice) { if (done != null) done(false); return; }
            Purchase(monsterItem, monsterPrice, CoinCode, ok =>
            {
                if (ok) MonsterChoice.Adopt(new[] { monsterItem });
                if (done != null) done(ok);
            });
            return;
        }
        string item = ModMenuAccess.ItemOf(sku);
        int price = GillaPurchases.CoinPrice(sku);
        if (string.IsNullOrEmpty(item) || price <= 0)
        {
            Debug.LogWarning("[GillaEconomy] nothing in the catalog for " + sku);
            if (done != null) done(false);
            return;
        }
        if (Coins.Balance < price) { if (done != null) done(false); return; }
        Purchase(item, price, CoinCode, done);
    }

    // ------------------------------------------------------------------ earning / spending currencies

    public static void AddCurrency(string code, int amount)
    {
        if (!Active || amount <= 0 || !SignedIn) return;
        if (UseV2) { OweV2(code, amount); return; }
        pending++;
        PlayFabClientAPI.AddUserVirtualCurrency(new AddUserVirtualCurrencyRequest { VirtualCurrency = code, Amount = amount },
            _ => { pending--; },
            error =>
            {
                pending--;
                if (TryV2Instead(error)) { OweV2(code, amount); return; }
                Warn("couldn't add " + amount + " " + code + " (allow clients to add virtual currency in the title's API Features)", error);
                Sync();
            });
    }

    public static void SubtractCurrency(string code, int amount)
    {
        if (!Active || amount <= 0 || !SignedIn) return;
        if (UseV2) { OweV2(code, -amount); return; }
        pending++;
        PlayFabClientAPI.SubtractUserVirtualCurrency(new SubtractUserVirtualCurrencyRequest { VirtualCurrency = code, Amount = amount },
            _ => { pending--; },
            error =>
            {
                pending--;
                if (TryV2Instead(error)) { OweV2(code, -amount); return; }
                Warn("couldn't take " + amount + " " + code + " (allow clients to subtract virtual currency in the title's API Features)", error);
                Sync();
            });
    }

    private static void Warn(string what, PlayFabError error)
    {
        LastError = error != null ? error.ErrorMessage : what;
        Debug.LogWarning("[GillaEconomy] " + what + ": " + (error != null ? error.GenerateErrorReport() : "unknown error"));
    }

    private class Runner : MonoBehaviour
    {
        private void Update()
        {
            if (!Active || !SignedIn) return;
            FlushV2();
            if (!syncing && pending == 0 && !OwesV2 && Time.unscaledTime >= nextSync) Sync();
        }
    }
}
