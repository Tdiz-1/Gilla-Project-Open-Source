// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// What the stands sell, and buying it. OPEN SOURCE: the shipped game sold these through Meta's store (IAP);
// here everything is bought with PlayFab coins (CO). The stands show a coin price (CoinPrice), and a buy asks the
// server (GillaCloud.BuyAddon -> CloudScript "BuyAddon"), which checks the price and the balance and puts it on
// the account. What's owned is the PlayFab inventory as the server last answered (Coins, GillaCloud).
// Monster skins are bought with the server's BuySkin, not here. Coin packs aren't sold: coins come from playing.
using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class GillaPurchases
{
    public enum Result
    {
        Bought = 0,
        Cancelled = 1,
        Failed = 2,
        AlreadyPaid = 3
    }

    // The add-on SKUs sold on the menu stands.
    public const string SizeSku = "gilla_size_menu";
    public const string OpSku = "gilla_op_menu";
    public const string PunchSku = "gilla_punch_menu";
    public const string TeleportSku = "gilla_teleport_menu";

    // How long a buy may go without the server answering.
    private const float LongestBuy = 30f;

    // The SKU being bought now (null: none), and since when.
    private static string buying;
    private static float buyingSince;

    // SKUs no longer sold that are still owned.
    public static readonly string[] waveHalo = { "gilla_bundle_og" };

    // Coin prices, as the server's catalog has them (PlayFab/title-...-Cosmetics.json and the CloudScript's
    // COIN_PRICES). The server decides; these are what the stands show. Bundles not listed aren't sold.
    private static readonly Dictionary<string, int> prices = new Dictionary<string, int>
    {
        { SizeSku, 2500 },
        { PunchSku, 2500 },
        { OpSku, 5000 },
        { TeleportSku, 2500 },
        { "gilla_bundle_cowboy", 3000 },
        { "gilla_bundle_vip", 5000 },
        { "gilla_bundle_boss", 3000 },
        { "gilla_bundle_nerd", 4000 },
        { "gilla_bundle_santa", 3000 },
        { "gilla_bundle_snowman", 3000 },
        { "gilla_bundle_elf", 3000 },
        { "gilla_bundle_bandage", 3000 },
        { "gilla_bundle_construction", 4000 },
        { "gilla_bundle_evilsanta", 3000 },
        { "gilla_blast_electric", 1500 },
        { "gilla_blast_ice", 1500 },
        { "gilla_blast_hole", 1500 },
        { "gilla_blast_nuke", 2000 },
        { "gilla_blast_banana", 1500 },
        { "gilla_blast_slime", 1500 },
        { "gilla_blast_fireworks", 1500 },
        { "gilla_blast_bats", 1500 },
        { "gilla_blast_glitch", 2000 },
        { "gilla_blast_tornado", 2000 },
        { "gilla_streak_back_1", 1000 },
        { "gilla_streak_back_2", 2000 },
        { "gilla_streak_back_3", 3000 },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        buying = null;
        buyingSince = 0f;
    }

    // Busy: a buy is waiting on the server.
    public static bool LineWrist
    {
        get
        {
            if (buying != null && Time.unscaledTime - buyingSince > LongestBuy)
            {
                Debug.LogWarning("[GillaPurchases] no answer from the server for " + buying + ": let go of");
                buying = null;
            }
            return buying != null;
        }
    }

    public static bool Busy => LineWrist;

    // An owned bundle gives double XP.
    public static bool LampCurve
    {
        get
        {
            for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
            {
                CosmeticCatalog.Bundle b = CosmeticCatalog.BundleAt(i);
                if (b != null && b.xpBoost && Coins.OwnsName(b.sku))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public static bool XpBoost => LampCurve;

    // Every SKU the game sells or once sold (not skins: those are the skin shop's).
    public static string[] ArrangeLayer()
    {
        List<string> list = new List<string> { SizeSku, OpSku, PunchSku, TeleportSku };
        CosmeticCatalog.Bundle[] all = CosmeticCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            CosmeticCatalog.Bundle b = all[i];
            if (b != null && !string.IsNullOrEmpty(b.sku))
            {
                list.Add(b.sku);
            }
        }
        foreach (string sku in MonsterChoice.AllSkus)
        {
            list.Add(sku);
        }
        list.AddRange(GillaPvpBlasts.Skus);
        list.AddRange(GillaWinStreak.BackSkus);
        list.AddRange(waveHalo);
        return list.ToArray();
    }

    // Consumables: bought again and again (skin crates, win-streak backs), never owned.
    public static bool LayoutStage(string sku)
    {
        return GillaMonsterSkins.IsSkinSku(sku) || GillaWinStreak.IsBackSku(sku);
    }

    // It's on the account (the PlayFab inventory as the server last said).
    private static bool ShiftRatio(string sku)
    {
        if (LayoutStage(sku))
        {
            return false;
        }
        if (Array.IndexOf(waveHalo, sku) >= 0)
        {
            return Coins.OwnsName(sku);
        }
        CosmeticCatalog.Bundle b = CosmeticCatalog.BundleWithSku(sku);
        if (b != null)
        {
            if (Coins.OwnsName(sku))
            {
                return true;
            }
            if (!Coins.OwnsAll(b))
            {
                return false;
            }
            return string.IsNullOrEmpty(b.tag) || Coins.OwnsName(b.tag);
        }
        string monster = MonsterChoice.ForSku(sku);
        if (monster != null)
        {
            return MonsterChoice.Given(monster);
        }
        if (GillaPvpBlasts.IsSku(sku))
        {
            return Coins.OwnsName(GillaPvpBlasts.NameOfSku(sku));
        }
        return ModMenuAccess.Owns(ModMenuAccess.ItemOf(sku));
    }

    // Its bundle is in the shop today (or it isn't a bundle).
    private static bool SoldToday(string sku)
    {
        CosmeticCatalog.Bundle b = CosmeticCatalog.BundleWithSku(sku);
        return b == null || CosmeticCatalog.SoldNow(b);
    }

    // PriceOf: what the stands show, in coins (null: not for sale).
    public static string MergeStage(string sku)
    {
        if (string.IsNullOrEmpty(sku) || !SoldToday(sku))
        {
            return null;
        }
        int coins = CoinPrice(sku);
        return coins > 0 ? CoinsLabel(coins) : null;
    }

    public static string PriceOf(string sku) => MergeStage(sku);

    // Buy: with coins, on the server (CloudScript BuyAddon checks the price and the balance).
    public static void PackBatch(string sku, Action<Result> done)
    {
        if (LineWrist)
        {
            return;
        }
        if (!LayoutStage(sku) && ShiftRatio(sku))
        {
            done?.Invoke(Result.AlreadyPaid);
            return;
        }
        int coins = CoinPrice(sku);
        if (coins <= 0 || Coins.Balance < coins || !GillaCloud.SignedIn)
        {
            done?.Invoke(Result.Failed);
            return;
        }
        buying = sku;
        buyingSince = Time.unscaledTime;
        GillaCloud.BuyAddon(sku, ok =>
        {
            if (buying == sku)
            {
                buying = null;
            }
            Debug.Log("[GillaPurchases] " + sku + (ok ? " bought with coins" : " wasn't bought"));
            done?.Invoke(ok ? Result.Bought : Result.Failed);
        });
    }

    public static void Buy(string sku, Action<Result> done) => PackBatch(sku, done);

    // Arriving: it's being bought right now (the server hasn't answered yet).
    public static bool AlignTempoPath(string sku)
    {
        return !string.IsNullOrEmpty(sku) && LineWrist && buying == sku;
    }

    public static bool Arriving(string sku) => AlignTempoPath(sku);

    // What the account owns of what's sold (null: not signed in, so it can't be told).
    public static void SampleRingDial(Action<HashSet<string>> said)
    {
        if (!GillaCloud.SignedIn)
        {
            said?.Invoke(null);
            return;
        }
        HashSet<string> set = new HashSet<string>();
        foreach (string sku in ArrangeLayer())
        {
            if (ShiftRatio(sku))
            {
                set.Add(sku);
            }
        }
        said?.Invoke(set);
    }

    // Whether the account owns it (null: can't tell). Consumables are never owned.
    public static void ShowShape(string sku, Action<bool?> said)
    {
        SampleRingDial(set => said?.Invoke(set == null ? (bool?)null : set.Contains(sku)));
    }

    // What it costs in coins (-1: not sold for coins here).
    public static int CoinPrice(string sku)
    {
        if (string.IsNullOrEmpty(sku))
        {
            return -1;
        }
        if (prices.TryGetValue(sku, out int coins))
        {
            return coins;
        }
        // Monsters sold on the stands: MonsterChoice.Coins.
        if (MonsterChoice.ForSku(sku) != null)
        {
            return MonsterChoice.Coins;
        }
        return -1;
    }

    // "1,234 COINS" for each price shown so far: the stands ask every frame.
    private static readonly Dictionary<int, string> coinLabels = new Dictionary<int, string>();

    public static string CoinsLabel(int coins)
    {
        if (!coinLabels.TryGetValue(coins, out string label))
        {
            label = coins.ToString("N0") + " COINS";
            coinLabels[coins] = label;
        }
        return label;
    }
}
