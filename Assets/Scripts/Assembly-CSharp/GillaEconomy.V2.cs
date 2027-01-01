// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaEconomy on PlayFab's Economy v2: titles made after Nov 1 2026 can't call the legacy economy (GetUserInventory,
// PurchaseItem, virtual currencies...), so with Settings.economy on Auto the first legacy refusal moves the session here
// (V2Only: always here).
//
// The Economy v2 catalog holds the same items as the legacy one, each with its legacy item id as its Friendly ID
// (uploaded from the game's own data: Unity menu Gilla > PlayFab > Upload Economy v2 Catalog; see PlayFab/README.md):
//  - coins and bolts are currency items (Friendly IDs Settings.coinCurrency / boltCurrency: CO, BO)
//  - buying is PurchaseInventoryItems at the catalog's price, which PlayFab checks, as PurchaseItem did
//  - a bundle unpacks into its items (and its bonus coins) plus a marker item, "<bundle>Bundle", whose
//    DisplayProperties.bundleOf names the bundle, so the account still owns the bundle by its name
//  - there are no containers: the skin crate rolls here and buys the skin it rolled (GillaMonsterSkins)
//  - coins and bolts earned or spent in play go through the CloudScript (handlers.Economy), since PlayFab treats
//    adding to an inventory as a server call; if the server can't, the game asks PlayFab itself. The starting coins
//    (the legacy currencies' initial deposit) come from there too, once per account.
using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.EconomyModels;
using PlayFab.Json;
using UnityEngine;

public static partial class GillaEconomy
{
    private const string FriendlyIdType = "FriendlyId";
    private const string ServerFunction = "Economy";
    private const float FlushEvery = 4f;     // coins/bolts earned in play are sent at most this often (v2 write limits)

    private static bool v2Chosen;            // Auto: the legacy economy refused this session
    private static bool v2Worked;            // an Economy v2 read went through this session
    private static bool v2StartAsked;
    private static bool v2CatalogKnown;
    private static bool v2CatalogReading;
    private static float v2CatalogAt = -9999f;
    private static bool v2Flushing;
    private static float v2FlushAt;
    private static readonly Dictionary<string, string> v2NameOf = new Dictionary<string, string>();   // catalog id -> Friendly ID
    private static readonly Dictionary<string, string> v2IdOf = new Dictionary<string, string>();     // Friendly ID -> catalog id
    private static readonly Dictionary<string, string> v2BundleOf = new Dictionary<string, string>(); // marker -> its bundle
    private static readonly Dictionary<string, KeyValuePair<string, int>> v2PriceOf = new Dictionary<string, KeyValuePair<string, int>>();
    private static readonly Dictionary<string, int> v2Owed = new Dictionary<string, int>();         // currency -> amount not sent yet
    private static readonly List<Action<bool>> v2CatalogWaiting = new List<Action<bool>>();
    private static readonly HashSet<string> v2Said = new HashSet<string>();

    /// <summary>This session's account is in PlayFab's Economy v2 (the title refused the legacy economy, or V2Only).</summary>
    public static bool UsingV2 { get { return UseV2; } }

    private static bool UseV2
    {
        get { return Settings.economy == GillaEconomySettings.EconomyMode.V2Only || v2Chosen; }
    }

    /// <summary>The Economy v2 catalog has been read (prices and ids known).</summary>
    public static bool CatalogV2Known { get { return v2CatalogKnown; } }

    private static bool OwesV2 { get { return v2Owed.Count > 0 || v2Flushing; } }

    private static void ForgetV2()
    {
        v2Chosen = false;
        v2Worked = false;
        v2StartAsked = false;
        v2CatalogKnown = false;
        v2CatalogReading = false;
        v2CatalogAt = -9999f;
        v2Flushing = false;
        v2FlushAt = 0f;
        v2NameOf.Clear();
        v2IdOf.Clear();
        v2BundleOf.Clear();
        v2PriceOf.Clear();
        v2Owed.Clear();
        v2CatalogWaiting.Clear();
        v2Said.Clear();
    }

    /// <summary>The title refused a legacy economy call outright (rather than the network or a rate limit failing it).</summary>
    public static bool LegacyRefused(PlayFabError error)
    {
        if (error == null) return false;
        switch (error.Error)
        {
            case PlayFabErrorCode.APINotIncludedInTitleUsageTier:
            case PlayFabErrorCode.APIRequestsDisabledForTitle:
            case PlayFabErrorCode.ApiNotEnabledForTitle:
            case PlayFabErrorCode.ApiDisabledForMigration:
                return true;
        }
        // "This request is not allowed due to API usage limits for the title." (new titles, legacy economy)
        string said = error.ErrorMessage ?? "";
        return said.IndexOf("API usage limits", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // On Auto, a legacy refusal moves this session to Economy v2 (true: go on there).
    private static bool TryV2Instead(PlayFabError error)
    {
        if (v2Chosen) return true;
        if (Settings.economy != GillaEconomySettings.EconomyMode.Auto || !LegacyRefused(error)) return false;
        v2Chosen = true;
        Debug.Log("[GillaEconomy] this PlayFab title refuses the legacy economy (\"" + error.ErrorMessage + "\"): using Economy v2 for this session");
        return true;
    }

    // ------------------------------------------------------------------ reading

    private static void SyncV2()
    {
        if (!v2CatalogKnown)
        {
            ReadCatalogV2(ok =>
            {
                if (ok) ReadInventoryV2(null, new List<InventoryItem>(), 0);
                else syncing = false;
            });
            return;
        }
        ReadInventoryV2(null, new List<InventoryItem>(), 0);
    }

    /// <summary>Reads the Economy v2 catalog (ids, Friendly IDs, prices); done(true) once it's known.</summary>
    public static void ReadCatalogV2(Action<bool> done)
    {
        if (done != null) v2CatalogWaiting.Add(done);
        if (v2CatalogReading) return;
        v2CatalogReading = true;
        v2CatalogAt = Time.unscaledTime;
        SearchPage(null, new List<CatalogItem>(), 0);
    }

    private static void SearchPage(string token, List<CatalogItem> found, int page)
    {
        var request = new SearchItemsRequest { Count = 50, ContinuationToken = token };
        try
        {
            PlayFabEconomyAPI.SearchItems(request, result =>
            {
                if (result.Items != null) found.AddRange(result.Items);
                if (!string.IsNullOrEmpty(result.ContinuationToken) && page < 40)
                {
                    SearchPage(result.ContinuationToken, found, page + 1);
                    return;
                }
                TakeCatalogV2(found);
                CatalogV2Done(true);
            }, error =>
            {
                WarnV2("couldn't read the Economy v2 catalog (is Economy v2 on for this title, and the catalog uploaded? PlayFab/README.md)", error);
                CatalogV2Done(false);
            });
        }
        catch (Exception e)
        {
            WarnV2("couldn't ask for the Economy v2 catalog: " + e.Message, null);
            CatalogV2Done(false);
        }
    }

    private static void CatalogV2Done(bool ok)
    {
        v2CatalogReading = false;
        Action<bool>[] waiting = v2CatalogWaiting.ToArray();
        v2CatalogWaiting.Clear();
        foreach (Action<bool> w in waiting) w(ok);
    }

    private static void TakeCatalogV2(List<CatalogItem> items)
    {
        v2NameOf.Clear();
        v2IdOf.Clear();
        v2BundleOf.Clear();
        v2PriceOf.Clear();
        foreach (CatalogItem item in items)
        {
            string name = FriendlyOf(item);
            if (name == null) continue;
            v2NameOf[item.Id] = name;
            v2IdOf[name] = item.Id;
            string bundle = DisplayText(item.DisplayProperties, "bundleOf");
            if (!string.IsNullOrEmpty(bundle)) v2BundleOf[name] = bundle;
        }
        // prices name their currency by its catalog id
        foreach (CatalogItem item in items)
        {
            string name = FriendlyOf(item);
            if (name == null || item.PriceOptions == null || item.PriceOptions.Prices == null) continue;
            foreach (CatalogPrice price in item.PriceOptions.Prices)
            {
                if (price == null || price.Amounts == null || price.Amounts.Count != 1 || price.Amounts[0] == null) continue;
                string currency;
                if (price.Amounts[0].ItemId != null && v2NameOf.TryGetValue(price.Amounts[0].ItemId, out currency))
                {
                    v2PriceOf[name] = new KeyValuePair<string, int>(currency, price.Amounts[0].Amount);
                    break;
                }
            }
        }
        v2CatalogKnown = true;
        Debug.Log("[GillaEconomy] Economy v2 catalog: " + v2IdOf.Count + " items, " + v2PriceOf.Count + " with a price");
        if (!v2IdOf.ContainsKey(CoinCode) || !v2IdOf.ContainsKey(BoltCode))
        {
            WarnV2("the Economy v2 catalog has no currency with the Friendly ID " + CoinCode + " or " + BoltCode
                + ": upload it from Unity (Gilla > PlayFab > Upload Economy v2 Catalog, PlayFab/README.md)", null);
        }
    }

    private static string FriendlyOf(CatalogItem item)
    {
        if (item == null || string.IsNullOrEmpty(item.Id) || item.AlternateIds == null) return null;
        foreach (CatalogAlternateId a in item.AlternateIds)
        {
            if (a != null && a.Type == FriendlyIdType && !string.IsNullOrEmpty(a.Value)) return a.Value;
        }
        return null;
    }

    private static string DisplayText(object properties, string key)
    {
        var map = properties as IDictionary<string, object>;
        object value;
        return map != null && map.TryGetValue(key, out value) && value != null ? value.ToString() : null;
    }

    /// <summary>An item's Economy v2 price in coins (false: not known, or not priced in coins).</summary>
    public static bool CoinPriceV2(string item, out int price)
    {
        KeyValuePair<string, int> p;
        price = 0;
        if (item == null || !v2PriceOf.TryGetValue(item, out p) || p.Key != CoinCode || p.Value <= 0) return false;
        price = p.Value;
        return true;
    }

    private static void ReadInventoryV2(string token, List<InventoryItem> found, int page)
    {
        var request = new GetInventoryItemsRequest { Count = 50, ContinuationToken = token };
        try
        {
            PlayFabEconomyAPI.GetInventoryItems(request, result =>
            {
                if (result.Items != null) found.AddRange(result.Items);
                if (!string.IsNullOrEmpty(result.ContinuationToken) && page < 40)
                {
                    ReadInventoryV2(result.ContinuationToken, found, page + 1);
                    return;
                }
                // a purchase or coins still on their way: they read the account again when they're through
                if (pending == 0 && !OwesV2) AdoptV2(found);
                SyncDone();
            }, error =>
            {
                syncing = false;
                WarnV2("couldn't read the account's coins and items (Economy v2)", error);
            });
        }
        catch (Exception e)
        {
            syncing = false;
            WarnV2("couldn't ask for the account's coins and items (Economy v2): " + e.Message, null);
        }
    }

    // After a read: a sync asked for meanwhile goes now.
    private static void SyncDone()
    {
        syncing = false;
        if (syncAgain) { syncAgain = false; Sync(); }
    }

    private static void AdoptV2(List<InventoryItem> items)
    {
        int coins = 0, bolts = 0, unknown = 0;
        var names = new HashSet<string>();
        foreach (InventoryItem item in items)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) continue;
            int amount = item.Amount.HasValue ? item.Amount.Value : 0;
            if (amount <= 0) continue;
            string name;
            if (!v2NameOf.TryGetValue(item.Id, out name)) { unknown++; continue; }
            if (name == CoinCode) coins += amount;
            else if (name == BoltCode) bolts += amount;
            else
            {
                string bundle;
                names.Add(v2BundleOf.TryGetValue(name, out bundle) ? bundle : name);
            }
        }
        // items the catalog didn't have when it was read: it's read again (at most once a minute)
        if (unknown > 0 && Time.unscaledTime - v2CatalogAt > 60f) v2CatalogKnown = false;
        if (!v2Worked)
        {
            v2Worked = true;
            Debug.Log("[GillaEconomy] read the account from Economy v2: " + coins + " coins, " + bolts + " bolts, " + names.Count + " items");
        }
        AdoptOwned(coins, bolts, names);
        if (!v2StartAsked && coins == 0 && names.Count == 0) AskStartingCoins();
    }

    // The legacy currencies had an initial deposit; Economy v2 has none, so the server gives them once per account.
    private static void AskStartingCoins()
    {
        v2StartAsked = true;
        var args = new Dictionary<string, object> { { "action", "start" } };
        GillaCloud.Run(ServerFunction, args, json =>
        {
            string refused = RefusedIn(json);
            if (refused != null)
            {
                WarnV2("the server didn't give the starting coins: " + refused, null);
                return;
            }
            Sync();
        }, why => WarnV2("the server didn't give the starting coins (" + why + "): upload the newest PlayFab/CloudScript/gilla_cloudscript.js", null));
    }

    // ------------------------------------------------------------------ buying

    private static void PurchaseV2(string itemId, int price, string currency, Action<bool> done)
    {
        string id, currencyId;
        if (!v2IdOf.TryGetValue(itemId, out id) || !v2IdOf.TryGetValue(currency, out currencyId))
        {
            LastError = "it isn't in the shop (Economy v2 catalog)";
            Debug.LogWarning("[GillaEconomy] can't buy " + itemId + ": " + (id == null ? itemId : "the currency " + currency)
                + " isn't in the Economy v2 catalog (upload it: Gilla > PlayFab > Upload Economy v2 Catalog)");
            if (Refused != null) Refused();
            if (done != null) done(false);
            Sync();
            return;
        }
        pending++;
        var request = new PurchaseInventoryItemsRequest
        {
            Item = new InventoryItemReference { Id = id },
            Amount = 1,
            PriceAmounts = new List<PurchasePriceAmount> { new PurchasePriceAmount { ItemId = currencyId, Amount = price } },
            DeleteEmptyStacks = true,
        };
        try
        {
            PlayFabEconomyAPI.PurchaseInventoryItems(request, result =>
            {
                pending--;
                Debug.Log("[GillaEconomy] bought " + itemId + " for " + price + " " + currency + " (Economy v2)");
                if (done != null) done(true);
                Sync();
            }, error =>
            {
                pending--;
                Warn("PlayFab refused " + itemId + " (" + price + " " + currency + ", Economy v2)", error);
                if (Refused != null) Refused();
                if (done != null) done(false);
                Sync();      // puts back what was applied locally
            });
        }
        catch (Exception e)
        {
            pending--;
            LastError = e.Message;
            Debug.LogWarning("[GillaEconomy] couldn't ask to buy " + itemId + ": " + e.Message);
            if (done != null) done(false);
            Sync();
        }
    }

    // ------------------------------------------------------------------ coins and bolts earned / spent in play

    private static void OweV2(string code, int amount)
    {
        if (string.IsNullOrEmpty(code) || amount == 0) return;
        int n;
        v2Owed.TryGetValue(code, out n);
        n += amount;
        if (n == 0) v2Owed.Remove(code);
        else v2Owed[code] = n;
        if (v2FlushAt <= 0f) v2FlushAt = Time.unscaledTime + FlushEvery;
    }

    // Sends what's owed, one currency at a time (GillaEconomy.Runner).
    private static void FlushV2()
    {
        if (v2Flushing || v2Owed.Count == 0 || Time.unscaledTime < v2FlushAt) return;
        string code = null;
        int amount = 0;
        foreach (KeyValuePair<string, int> kv in v2Owed) { code = kv.Key; amount = kv.Value; break; }
        v2Owed.Remove(code);
        v2Flushing = true;
        ChangeV2(code, amount, () =>
        {
            v2Flushing = false;
            v2FlushAt = v2Owed.Count > 0 ? Time.unscaledTime + 1f : 0f;
        });
    }

    private static void ChangeV2(string code, int amount, Action after)
    {
        var args = new Dictionary<string, object>
        {
            { "action", amount > 0 ? "earn" : "spend" },
            { "code", code },
            { "amount", Math.Abs(amount) },
        };
        GillaCloud.Run(ServerFunction, args, json =>
        {
            string refused = RefusedIn(json);
            if (refused == null) after();
            else ChangeV2Here(code, amount, refused, after);
        }, why => ChangeV2Here(code, amount, why, after));
    }

    // The server couldn't: asked of PlayFab straight from the game (PlayFab may not allow players this).
    private static void ChangeV2Here(string code, int amount, string serverSaid, Action after)
    {
        Action<PlayFabError> failed = error =>
        {
            WarnV2("couldn't " + (amount > 0 ? "add " : "take ") + Math.Abs(amount) + " " + code + " (Economy v2). The server said: " + serverSaid
                + ". Upload the newest PlayFab/CloudScript/gilla_cloudscript.js, which does this for the game", error);
            after();
            Sync();     // what PlayFab really has
        };
        InventoryItemReference item = ItemRef(code);
        try
        {
            if (amount > 0)
            {
                PlayFabEconomyAPI.AddInventoryItems(new AddInventoryItemsRequest { Item = item, Amount = amount }, _ => after(), failed);
            }
            else
            {
                PlayFabEconomyAPI.SubtractInventoryItems(new SubtractInventoryItemsRequest { Item = item, Amount = -amount, DeleteEmptyStacks = true }, _ => after(), failed);
            }
        }
        catch (Exception e)
        {
            WarnV2("couldn't ask PlayFab to change " + code + ": " + e.Message, null);
            after();
        }
    }

    private static InventoryItemReference ItemRef(string name)
    {
        string id;
        if (v2IdOf.TryGetValue(name, out id)) return new InventoryItemReference { Id = id };
        return new InventoryItemReference { AlternateId = new AlternateId { Type = FriendlyIdType, Value = name } };
    }

    // The "refused" of a CloudScript answer (null: none, it went through).
    private static string RefusedIn(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var map = PlayFabSimpleJson.DeserializeObject(json) as IDictionary<string, object>;
            object refused;
            if (map != null && map.TryGetValue("refused", out refused) && refused != null && refused.ToString().Length > 0) return refused.ToString();
        }
        catch (Exception)
        {
        }
        return null;
    }

    // Said once a session each (the account is read every minute).
    private static void WarnV2(string what, PlayFabError error)
    {
        LastError = error != null ? error.ErrorMessage : what;
        if (!v2Said.Add(what)) return;
        Debug.LogWarning("[GillaEconomy] " + what + (error != null ? ": " + error.GenerateErrorReport() : ""));
    }
}
