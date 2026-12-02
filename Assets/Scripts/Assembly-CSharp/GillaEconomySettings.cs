// Test-project economy switch (not in the shipped game). Lives at Assets/Resources/GillaEconomySettings.asset.
using UnityEngine;

[CreateAssetMenu(menuName = "Gilla/Economy Settings", fileName = "GillaEconomySettings")]
public class GillaEconomySettings : ScriptableObject
{
    [Tooltip("On: coins, bolts and owned cosmetics/add-ons come from the player's PlayFab account, and everything is bought " +
             "at the PlayFab catalog's prices (legacy economy, PurchaseItem). Meta's store (SKUs) is never used and nothing is free.\n" +
             "Off: the game's own economy (local coins + the original server's CloudScript, Meta SKUs on Quest).")]
    public bool usePlayFabEconomy = true;

    [Tooltip("The PlayFab catalog version the items live in (Economy > Catalogs (Legacy)).")]
    public string catalogVersion = "Cosmetics";

    [Tooltip("PlayFab virtual currency code for coins (2 capital letters).")]
    public string coinCurrency = "CO";

    [Tooltip("PlayFab virtual currency code for bolts (2 capital letters).")]
    public string boltCurrency = "BO";

    [Tooltip("How often (seconds) the balance and inventory are re-read from PlayFab while signed in.")]
    public float resyncEvery = 60f;
}
