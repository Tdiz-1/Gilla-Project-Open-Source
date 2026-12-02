# PlayFab setup for the Gilla test project (legacy economy)

The game reads this switch: `Assets/Resources/GillaEconomySettings.asset` (Use PlayFab Economy on = everything is bought at
these PlayFab catalog prices with virtual currency; no Meta store / SKUs; nothing free). Title ID: `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset`.

1. **Economy (Legacy) > Currencies**: add
   - `CO` - display name **Coins**, initial deposit **500** (the game's starting balance)
   - `BO` - display name **Bolts**, initial deposit **0** (earned by mining/selling, spent in the bolt shop)
2. **Economy (Legacy) > Catalogs**: create catalog **Cosmetics** and *Upload JSON* -> `GillaCatalog_Cosmetics.json`.
   Set it as the primary catalog (optional; the game always names it).
3. **Title settings > API Features**: tick *Allow client to add virtual currency* (coins/bolts earned in play) and
   *Allow client to subtract virtual currency* (bolt shop). Purchases themselves use PurchaseItem, which checks the price.

Re-export after changing cosmetics or prices: Unity menu **Gilla > PlayFab > Export Legacy Catalog JSON**.
