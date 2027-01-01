// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Test-project economy switch (not in the shipped game). Lives at Assets/Resources/GillaEconomySettings.asset.
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Economy Settings", fileName = "GillaEconomySettings")]
public class GillaEconomySettings : ScriptableObject
{
    [Tooltip("On: coins, bolts and owned cosmetics/add-ons come from the player's PlayFab account, and everything is bought " +
             "at the PlayFab catalog's prices (legacy economy, PurchaseItem). Meta's store (SKUs) is never used and nothing is free.\n" +
             "Off: the game's own economy (local coins + the original server's CloudScript, Meta SKUs on Quest).")]
    public bool usePlayFabEconomy = true;

    public enum EconomyMode { Auto, LegacyOnly, V2Only }

    [Tooltip("Which PlayFab economy the account lives in.\n" +
             "Auto: the legacy economy, and PlayFab's Economy v2 when the title refuses legacy calls (titles made after " +
             "Nov 1 2026 can't use the legacy economy).\n" +
             "LegacyOnly: only the legacy economy.\n" +
             "V2Only: only Economy v2 (to try it on an older title). Economy v2 setup: PlayFab/README.md.")]
    public EconomyMode economy = EconomyMode.Auto;

    [Tooltip("The PlayFab catalog version the items live in (Economy > Catalogs (Legacy)).")]
    public string catalogVersion = "Cosmetics";

    [Tooltip("PlayFab virtual currency code for coins (2 capital letters). In Economy v2 it's the coins currency item's Friendly ID.")]
    public string coinCurrency = "CO";

    [Tooltip("PlayFab virtual currency code for bolts (2 capital letters). In Economy v2 it's the bolts currency item's Friendly ID.")]
    public string boltCurrency = "BO";

    [Tooltip("How often (seconds) the balance and inventory are re-read from PlayFab while signed in.")]
    public float resyncEvery = 60f;
}
