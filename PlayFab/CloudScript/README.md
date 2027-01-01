<!--
// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
-->
# gilla_cloudscript.js: what changed

`gilla_cloudscript.js` is V82's script plus a handler for every CloudScript function the rebuilt game calls. It is PlayFab CloudScript (Legacy), plain ES5. `node --check` passes, and the handlers were run against a mock PlayFab server.

The game is open source now: no anti-cheat, no sign-in/auth gating, no Meta store. Everything is bought with the title's coins (`CO`). Bolts are `BO`.

## What changed in the existing part

These handlers are unchanged: reportPlayer, botReport, Economy, Admin, ModAct, SkinDupe, Poll, PollVote and the helpers (inventoryOf, v2Change, giveCurrency...). Only these things changed:

- **The owner's values were moved out.**
  - `STAFF` lists are empty.
  - `DISCORD_WEBHOOK_URL` is still `REPLACE_ME`.
  - `POLL_URL` is `""` (no poll). `pollQuestion` returns `""` when it is empty, instead of fetching.
  - Put your own values in STAFF, POLL_URL and CLOSED_LIST_ACCOUNT before uploading it to your title.
- **The auto-ban was removed.**
  - `banNotStaff` (it banned for 7 days and posted to Discord) is now `notStaff`: it answers `{ refused: "not staff" }` and does nothing else. Admin and ModAct use it.
  - `NOT_STAFF_BAN_HOURS` is gone.
- **Publish no longer checks the headset's flags.** It no longer bans when `ownerMenu`/`staffMenu` are on for a non-staff account. Roles still come only from STAFF, and "Shown" is still written from the inventory.

## Storage the new functions use

All of this is server-only. Each item below is a user internal data key unless it says otherwise.

| Key | Holds |
|---|---|
| `Gilla.Account` | XP, today's claimed quests, advent doors, the day's daily coins, op ids (so a resent op is done once), item serials and the stash, things the catalog doesn't have (`extra`), and bundle skus bought |
| `Gilla.Streak` | the win streak: current, best, lost and when, buy-backs, stake, hunts counted |
| `Gilla.Skins` | the day's skin-shop pick and the skin worn per monster |
| `Gilla.Friends` | friends, requests, blocked, news, names |
| `Gilla.Party`, `Gilla.PartyOf`, `Gilla.PartyAsks` | the party, which party you're in, and invites to you |
| `Gilla.ModLimits` | the staff member's action rate limit |
| Statistic `WinStreak` | the streak board. Let PlayFab create it on first update, with aggregation "Last" |
| Title internal data `Gilla.Online` | the players-per-mode counts |

## Tables the owner may edit (top of the new section)

| Table | What it is |
|---|---|
| `COIN_PRICES` | coin prices for skus/items the catalog has no CO price for: monsters Auger/Grapple/Brute, the Bandage/Construction/EvilSanta/OG bundles, PvP blasts, streak buy-backs. A catalog price always wins. |
| `SKIN_PRICES` | **monster skin prices by rarity: Common 500, Rare 1000, Epic 2000, Legendary 4000** |
| `SKIN_RATES` | each rarity's base chance of being the day's skin (60/26/10/4 %) |
| `BOLT_PRICES` | the bolt shop, which must match `GillaBoltShop.Catalog` |
| `DAILY_COINS` (100), `QUEST_COINS` (50) | daily coins and coins per quest claimed |
| `BUNDLE_GIVES_COINS` (false) | whether a coin-bought bundle also pays out the coins it came with in the store days |
| `EARN_MOST_PER_CALL`, `EARN_MOST_PER_DAY` (0 = no limit) | optional caps on bolts earned |
| `STREAK_BUYABLE_FROM` (3), `STREAK_BACK_MS` (12 h), `STREAK_TOP_FROM` (3) | the win streak's buy-back window and board |
| `FRIENDS_MOST` (100), `FRIENDS_PAGE` (8), `FRIEND_ACTIONS_PER_HOUR` (120), `PRESENCE_STALE_MS` (4 min) | friends |
| `PARTY_MOST` (5), `PARTY_INVITE_MS` (10 min) | party |
| `LOBBY_KICK_MINUTES` (720), `CLOSED_CODES_MOST` (50), `MOD_ACTIONS_PER_HOUR` (60) | staff menu |
| `CLOSED_LIST_ACCOUNT` | the PlayFab ID whose read-only data holds closed room codes. It must equal `GillaModeration.ClosedListAccount` in the C#. Empty means "closecode" isn't available. |
| `SKU_ITEMS`, `BUNDLES` | the game's sku → catalog item / bundle mapping |
| `QUEST_XP`, `ADVENT_GIFTS` | must match `GillaQuests.Pool` and `GillaAdvent.Gifts` |

`FALLBACK_PRICES`, `FALLBACK_BUNDLES` and `FALLBACK_SKINS` are a copy of `title-1C9B1A-Cosmetics.json`. They are used only when the legacy catalog can't be read (an Economy v2 title).

## Functions added

**Reply** means `GillaCloud.Reply`, the whole account:
- `day` (days since 2026-01-01 UTC, as `GillaQuests.Day`), `coins`, `bolts`, `xp`
- `owned`: inventory items, things not in the catalog, bundle skus and tags, and the staff tags from STAFF
- `claimed` (today's quest pool indices), `advent` (door bits), `dailyGiven`, `nextDaily`, `given`, `serial`, `puts`
- the streak fields: `streak`, `streakBest`, `streakLost`, `streakBuys`, `boughtStreak`, `streakBackLeft` (ms left), `streakBackSku`, `streakBackUsd` (e.g. "1000 COINS"), `streakRefused`, `vouched`, `vouchesBad`
- `refused` when something was refused

### The account (GillaCloud's queue and calls)

| Function | Called by | Args | Reply / notes |
|---|---|---|---|
| GetState | GillaCloud.FillSpot / WidenCycle | none | Reply. Gives the day's coins once per UTC day: `DAILY_COINS`, or a bundle's `daily` (VIP 150). On Economy v2, also gives `STARTING_COINS` once. |
| Earn | queue "E:" (Coins.PickFinger) | `amount`, `op` | Reply. Adds bolts. Over the optional caps: `refused` "pace-limit"/"day-limit", with `given` = the amount paid. |
| SpendBolts | queue "S:" (Coins.SettleKnob) | `item`, `op` | Reply. `BOLT_PRICES[item]` in bolts. `serial` = the item's number. Refusals: "not-enough-bolts", "not-for-sale". |
| BuyXp | queue "X:" (GillaLevelPanel.BuyXp) | `xp` (≤10000), `op` | Reply. One bolt per XP. XP ×1.5 with VIP. "not-enough-bolts". |
| Buy | queue "B:" (Coins.DropGrain) | `names[]` | Reply. Each cosmetic at its catalog CO price. "not-enough-coins", "not-for-sale". |
| BuyBundle | queue "U:" (Coins.ShowTotal) | `bundle` (the game's bundle name) | Reply. As a BuyAddon bundle. |
| OwnerGive | queue "G:" (ModMenu.part7) | `coins`, `bolts`, `xp` | Reply. Owners/devs only; otherwise `{refused:"not staff"}`. |
| RedeemPurchases | queue "P:" (GillaPurchases, GillaStreakBoard, GillaMonsterSkins) | `skus[]` | Reply. There's no Meta store: "" if the sku is owned already, else "no-real-money". |
| ClaimQuest | queue "Q:" (GillaQuests.Claim) | `day`, `quest` (pool index) | Reply. The quest must be one of today's three; the server repeats `GillaQuests.Pick` to check. Gives `QUEST_COINS` plus its XP. Refusals: "wrong-day", "not-today", "claimed". |
| OpenAdvent | queue "A:" (GillaAdvent.Open) | `door` (11..25) | Reply. The door's gift, from midnight UTC on Dec `door`. Refusals: "bad", "open", "not-yet". |
| HuntStake | queue "W:" (GillaWinStreak) | `hunt` | Reply. Kept. A stake that is never settled is let go; the game reports its own losses. |
| HuntResult | queue "V:" | `result` won/lost/void, `hunt`, `vouches[]`, `op` | Reply. Won: +1. Lost: 0, and the old streak can be bought back for 12 h if it was ≥3. Each hunt and op counts once. Vouches are counted (`vouched`) but not checked, since there is no anti-cheat. |
| PlayedRound | queue "H" | `{}` or `{won}` or `{won, hunt, op}` | Reply. With a hunt, the same as HuntResult won/lost. |
| StashPut | queue "K:" (GillaStash) | `serial`, `serials[]` | Reply. `puts` = how many were taken. |
| StashTake | queue "T:" (GillaStash) | `item` (a bolt-shop kind) | Reply. `serial` = a stashed one of that kind, otherwise a new number. |
| BuyAddon | GillaCloud.BuyAddon (GillaPurchases.PackBatch for coin-priced skus) | `sku` | Reply. `refused` "" when bought. See below. |

**BuyAddon skus:**
- Addon skus (`gilla_size_menu` etc.) map to SizeMenu / OPMenu / PunchMenu / TeleportMenu.
- `gilla_monster_*` map to Monster* items.
- `gilla_bundle_*` give the catalog bundle's contents and tag. The price is reduced by the share of the contents you already own, and the sku is recorded as owned.
- `gilla_blast_*` map to Blast* items.
- `gilla_streak_back_1..3` buy back the lost streak. You need at least the tier for your buy-back count, and the reply has `boughtStreak` = the streak given back.
- `gilla_coins_*` (ATM coin packs) are refused: coins can't be bought.
- `gilla_skin_*` are refused: skins are bought with BuySkin.
- Prices come from the catalog CO price, else `COIN_PRICES`.
- The check is: balance, then subtract, then grant. If the grant fails, the coins are given back.
- Refusals: "already-owned", "not-enough-coins", "not-for-sale", "unknown-sku", "nothing-to-buy-back", "price-changed".

### Monster skins (GillaMonsterSkins, GillaSkinCrate)

All three answer `GillaMonsterSkins.Answer`:
- `refused`, `bought`, `coins`, `bolts`, `owned[]`, `skins[]` (skins owned), `worn[{monster,skin}]`
- `shop{ monster, skin, rarity (lowercase), usd ("500 COINS"), sku, price (coins), day (UTC day), prices[{rarity,usd,sku}], bought, nextMs (ms to UTC midnight), odds[{rarity,chance %}], rates[...], all[{id,rarity,usd,sku,price}] }`

How the day's skin is picked: once per UTC day per player, among skins they don't own, weighted by `SKIN_RATES`. So it is never a duplicate. `skin` is "" when every skin is owned.

| Function | Called by | Args | Notes |
|---|---|---|---|
| SkinShop | GillaMonsterSkins.Refresh | none | the day's shop |
| EquipSkin | GillaMonsterSkins.Equip | `monster`, `skin` ("" takes it off) | `refused` "" when done. Other refusals: "not-owned", "wrong-monster", "no-such-skin". The worn skins are kept in `Gilla.Skins`. |
| **BuySkin** | **not called by the C# yet** | `{ skin: "<today's skin id>" }` (optional; if given it must be today's) | Takes `SKIN_PRICES[rarity]` coins and grants the MonsterSkin item. On success, `bought` = the skin, it's in `skins`, and `shop.bought` is true. |

**BuySkin refusals:** "changed" (the day's skin changed), "bought" (today's is bought already), "owned" (every skin is owned), "not-enough-coins", "server". These match the result strings `GillaSkinCrate.Buy` already maps.

**To wire it:** in `GillaMonsterSkins.Buy`, after the `Fresh()` checks, call `FlushBoundsRipple("BuySkin", {skin}, ...)` instead of the Meta checkout. Parse the answer with `Parse`/`Take`, and hand `refused ?? ""` to `done`. Also lift the "SOON" gate in `GillaSkinCrate.Why()`, which waits for a Meta price, and show `TodayPrice` coins.

### Win-streak board

| Function | Called by | Args | Reply |
|---|---|---|---|
| StreakKeys | GillaWinStreak.KeysNow | none | `{ vouchDay, now, vouchKey, vouchNext }`: random 32-byte base64url keys. Vouches aren't verified. |
| StreakTop | GillaStreakBoard | none | `{ top: [{ r, s, y, n }] }`: the WinStreak leaderboard, top 100, streaks ≥3. `y` = 1 marks your own row. |

### Staff

**ModAction** (called by ModMenu.Moderator via GillaCloud.QueuePath / StretchSwing, GillaBanHammer and GillaOwnerWatch). It is the game's version of ModAct. It uses the same staff list and `rank` helper; ModAct is untouched.
- **Args:** `{ action, player, minutes, reason, room }`, or `{ action:"closecode", code, minutes, reason }`.
- **Actions and what each writes:**
  - **mute** (5/15/60/360/1440/10080 min): `Muted` "v1:<ms>" (public) and `MutedWhy`.
  - **kick**: `Kicked` and `KickedWhy`.
  - **ban** (1–7 days): `server.BanUsers`, plus `Banned` and `BannedWhy`.
  - **permban** (owners): `Banned` "v1:perm".
  - **lobbykick**: `RoomKicked`, `RoomKickedFrom` = room and `RoomKickedWhy`, for `LOBBY_KICK_MINUTES`.
  - **reset** (owners): the target's CO and BO set to 0.
  - **closecode** (owners): `CLOSED_LIST_ACCOUNT`'s `ClosedCodes` = `{"CODE":[until,"why"]}` (public).
- **Reply:** `{ did, name, until }` or `{ refused }`, using the game's words: not-a-moderator, not-an-owner, an-owner, a-moderator, yourself, bad-player, no-such-player, bad-length, no-reason, bad-room, bad-action, bad-code, too-many-codes, too-many, too-fast.
- **Photon ids:** a `"uid:<photon id>"` player is answered `{refused:"bad-player", name:"bad-player"}`, because BindPhoton isn't served and there is no Photon→PlayFab map. ModSendTo checks its third callback value, which QueuePath fills from `name`, so this makes the game resend the action by PlayFab account.

### Friends (GillaFriends, the friends board)

**FriendsState** `{ page, quick }`:
- **Reply:** `{ friends[{id,name,code,on,known,kind,players,most}], asking[], asked[], blocked[], inbox[{t,k,id,n}] oldest first, page, pages, now, refused:"" }`.
- **Where friends are:** this is read from each friend's own user data `Presence` and `Name`, which the game writes. Only the `page`'s `FRIENDS_PAGE` friends are read; none with `quick`.
- **Offline:** a Presence older than `PRESENCE_STALE_MS`, or one marked offline, shows the friend as offline.

**FriendAsk / FriendAnswer / FriendCancel / FriendRemove / FriendBlock / FriendUnblock:**
- **Args:** `{ id, name? }`; FriendAnswer also takes `yes`.
- **Reply:** `{ did, name }` or `{ refused }`.
- **`did` values:** asked / friends / declined / cancelled / removed / blocked / unblocked.
- **`refused` values:** you-blocked, not-asked, full, bad-player, no-such-player, already, cant, not-friends, asked-already, not-blocked, too-many.
- **News:** both players get the news items the board knows: asked, friends, unadded, youunadded, blockedyou, youblocked, youunblocked.

### Party (GillaParty, GillaComputer.Party)

**PartyState** `{}`:
- **Reply:** `{ leader, members[{id,name,lead}] (leader first, you included), invited[{id,name}], asks[{id: leader, name}], at{on,kind,players,most,code}, ended, now }`.
- **`at`:** the leader's Presence. A "carried" code ending in "-" gets the lobby kind added back (`-MONSTER`...).
- **`ended`:** true once, after you were let go or the leader ended the party.

**PartyInvite `{id}`:**
- The invitee must be a friend.
- If you have no party, one is made with you as leader.
- The invitee gets an invite and a `partyasked` news item. That news is what makes their game look at the party page.

**PartyAnswer `{id: leader, yes}`, PartyLeave `{}`, PartyKick `{id}`:**
- **Reply:** `{ did, name }` or `{ refused }`.
- **`did` values:** invited / joined / declined / left / ended / kicked.
- **`refused` values:** in-party, not-in-party, not-leader, bad-player, no-such-player, gone, not-asked, you-blocked, not-friends, full, cant.

### Other

| Function | Called by | Args | Reply |
|---|---|---|---|
| OnlineReport | GillaOnline.ReportModes | `regular, monster, splash, sandbox, pvp, other, older, rooms, build` | `{ ok }`. Kept in title internal data `Gilla.Online`, at most once a minute. |
| PollState | GillaPoll.Ask | `{}` | the same as the existing Poll. PollVote already matched the game. |

reportPlayer is already there and its args match `GillaCloud.Reports()`. Economy is already there and matches GillaEconomy.V2.

## Game calls not served, and why

- **Alert** (GillaBotReport, GillaOwnerWatch): cheat/bot alerts. This is anti-cheat; the owner is removing the callers. The existing `botReport` stays for player reports to the moderators.
- **NetDrop** (GillaNetWatch): connection-drop reports to the auth side. Integrity and auth only; the callers are being removed.
- **BindPhoton** (GillaCloud.CollectDrift): Photon custom auth binding. There's no auth now. Because nothing maps Photon ids, ModAction answers "uid:" players with bad-player, and the game falls back to the account.
- **MoveReport** (GillaMoveCheck): movement-cheat reports. Anti-cheat.
- **Item proofs:** `GillaItemProof` reads read-only data `"Items"`, a proof list. Serials are still handed out (SpendBolts, StashTake), but no proof list is written. That is anti-cheat.

## Things the owner should know

- **Prices differ between the stands and the server.**
  - Bundles: the game's stands show the C# `CoinPrice`, 1,000 coins per old dollar (Cowboy 5,000, VIP 9,000). The server charges the **catalog** price (Cowboy 3,000, VIP 5,000), less the share already owned.
  - To make them match, change the catalog prices, or `CoinPrice` in the C#.
- **Some coin buys don't reach BuyAddon yet.** PvP blasts, streak buy-backs and the ATM still go to Meta's checkout in the C#, because `CoinPrice` returns -1 for them. BuyAddon is ready for blasts and buy-backs once `GillaPurchases.CoinPrice` gives them a price.
- **Not everything is in the catalog yet:** MonsterAuger/Grapple/Brute, the Blast* items, TinySnowman, and the Bandage/Construction/EvilSanta cosmetics.
  - When bought or given, they are kept in `Gilla.Account.extra` and listed in `owned`.
  - Publish (others' view) shows inventory items only, so other players won't see these until you add them to the catalog.
- **The project's C# ignores the balance in skin answers.** In SkinShop/EquipSkin/BuySkin answers, `coins` and `owned` are ignored (`TakeRigStandIn` returns false). The balance updates on the next GetState.
- **API calls and the 12 h window.** Each function makes few PlayFab API calls. A FriendsState page reads up to `FRIENDS_PAGE` friends, so keep that ≤ 8 for CloudScript's per-call API limit. The win-streak buy-back window is 12 h, as the game's text says.
