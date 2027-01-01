<!--
// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
-->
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

## Titles made after November 1, 2026: Economy v2

PlayFab doesn't let titles created after November 1, 2026 use the legacy economy (every legacy call answers "This request is
not allowed due to API usage limits for the title"). The game then switches to Economy v2 by itself (`GillaEconomySettings.asset`,
Economy: Auto; V2Only tries it on an older title). On such a title, instead of steps 1-3:

1. Unity menu **Gilla > PlayFab > Upload Economy v2 Catalog**: fill in the title ID and its secret key (Title settings > Secret Keys;
   used for the upload only, never saved), then **Upload**. It turns Economy v2 on and adds the currencies `CO` (Coins) and
   `BO` (Bolts) and every item above, each with its item id as its Friendly ID. Monster skins cost their crate's price (Economy v2
   has no containers: the game rolls the crate and buys the skin), and each bundle also gives a marker item `<bundle>Bundle`.
   Run it again after changing cosmetics or prices.
2. Upload and deploy the newest `CloudScript/gilla_cloudscript.js`. Its `Economy` function gives each new account its 500
   starting coins and adds the coins and bolts earned in play (PlayFab doesn't let the game add to an inventory itself).
3. **Title settings > API Features**: untick *Disable player creation using Client/LoginWithCustomId*.

Give items or coins by hand under Players > the player > Inventory (V2), by Friendly ID (`PartyHat`, `CO`, a bundle like `Cowboy`).

## The poll board

The poll board in Main asks the CloudScript's `Poll` and `PollVote` functions (upload and deploy the newest
`CloudScript/gilla_cloudscript.js`; on either economy). The question is the text of the paste at `POLL_URL` near the end of
that file (empty in the open-source script: set it to your own paste's raw link): edit the paste to ask something new and the votes start again from 0;
an empty paste means no poll. The server reads the paste at most once a minute, and the boards ask every few minutes.
Each player has one YES / NO vote and can switch it. Votes are kept in Title Internal Data (`Gilla.PollVotes.0` .. `.F`,
plus `Gilla.PollQuestion`), and each player's own vote in their internal data (`Gilla.PollVote`). To start the same question
over from 0, change its text a little (any change is a new poll). Until the CloudScript has these functions the board shows the
paste's question and says voting isn't on yet.

What the board shows on top of that (set on the GillaPoll component, not here): `fakeVotes` (328,235) added to the real
votes, `fakeYesPercent` (65%) of them YES and the rest NO, percentages included; percentages appear once you've voted; and a
"NEXT QUESTION IN 2D 7H" countdown (`nextQuestionUtc`, starting over every `questionEveryDays` = 3) that is only shown.
The question still changes only when the paste does. The CloudScript keeps the real votes only. The lobby computer's
"Online Players" adds `GillaComputer.ShownOnlineExtra` (32359) to the real number.
