<!--
// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
-->
# Gilla CloudScript

`gilla_cloudscript.js` is the server side of the game: staff roles, ownership checks, the admin and staff menus, and reports to Discord. The game calls these functions with `ExecuteCloudScript`:

| Function | Called by | What it does |
|---|---|---|
| `Publish` | `GillaCloud.AskAdmin`: when a player signs in, and again whenever what they own changes | Answers the player's staff roles (`roles`, `admin` for owner/dev, `staff` for any role, `root` for owner) and writes what the account owns plus the staff tags it may wear to its read-only data key `Shown` (`v1:Item1,Item2,...`, public). Only the server can write read-only data. Every other player's game shows a cosmetic or tag on that account only if it's listed there (`GillaOwned.Filter`). Owners and devs list the whole catalog. |
| `Admin` | The owner menu's PLAYERS / BAN / GRANT pages (`ModMenu.Admin.cs`) | `info`, `give` (coins, bolts), `ban` (hours, 0 = for good), `unban`, `role` (`op`, `size`, `punch` menus; `owner` gives or takes the dev role). Owners and devs only. Only an owner can change the dev role. An owner can't be banned. |
| `ModAct` | The staff menu (`ModMenu.Moderator.cs`) | `mute`, `kick`, `ban` (minutes, 0 = for good), `roomkick` (30 minutes out of that room), `clear` (lifts it all). Any staff role, and never on staff of the same or a higher role. It writes the target's read-only `MuteUntil`, `MuteWhy`, `KickUntil`, `KickWhy`, `RoomKick` (`room|until|why`), and the public `Muted` and `Banned` that other players read. |
| `reportPlayer` | `GillaCloud.Reported` (the leaderboard's REPORT) | Posts a player report to Discord. Arguments: `reportedId`, `reportedName`, `reason`, `comment`, `room`, `reporter`, `reporterName`, `time` (ms since 1970), `version`, `voice`. |
| `botReport` | `GillaBotReport.Tell` (odd things the game saw) | Posts it to Discord. Arguments: `kind`, `what`, `how`, `caller`, `by`, `count`, `room`, `build`, `version`. |
| `Economy` | `GillaEconomy` (Economy v2 titles only) | `start` gives a new account its 500 starting coins, once (internal data `Gilla.Started`). `earn` / `spend` add or take coins (`CO`) or bolts (`BO`) earned or spent in play (`code`, `amount`, at most 100,000 at once). Answers `{ refused }` when it can't. |

Anyone who isn't staff and calls `Admin` or `ModAct`, or whose game tells `Publish` it has a staff menu switched on, is banned for 7 days (`NOT_STAFF_BAN_HOURS`). The ban is posted to the Discord webhook too.

## Economy v2 (titles made after November 1, 2026)

PlayFab doesn't let titles created after November 1, 2026 use the legacy economy, so `server.GetUserInventory`, `GrantItemsToUser`, `AddUserVirtualCurrency` and the rest fail there. `Publish`, `Admin` (look up, give, menus) and `Economy` read and change the account in the legacy economy first and in Economy v2 when that fails (items by Friendly ID, see `PlayFab/README.md`). The script calls Economy v2 through CloudScript's `entity` API when it has the call, and otherwise through PlayFab's REST API with the title's entity token. PlayFab doesn't document Economy v2 calls from CloudScript (Legacy), so if neither works, the log says so, `Publish` uses the list of cosmetics the game read itself (staff tags still only come from `STAFF`), and the admin page can't give coins or menus. `SkinDupe` isn't used there: Economy v2 crates give no duplicates.

## Staff

Edit the `STAFF` block near the end of the file. Each role is a list of PlayFab IDs:

```js
var STAFF = {
    owner: ["YOUR_PLAYFAB_ID"],
    dev: [],
    admin: [],
    moderator: []
};
```

- **Make yourself the owner:** replace `YOUR_PLAYFAB_ID` with your own PlayFab ID (Game Manager, **Players**, pick the player, **PlayFab ID**; in game it's on the owner menu's DEBUG page).
- **Several people in a role:** `moderator: ["0123456789ABCDEF", "FEDCBA9876543210"]`.
- **Without uploading a new revision:** Game Manager, **Content → Title Data → Internal Data**, key `GillaStaff`, value JSON such as `{"admin":["0123456789ABCDEF"],"moderator":["FEDCBA9876543210"]}`. Those are added to the lists in the file. The owner menu's GRANT > OWNER toggle edits the `dev` list there.

| Role | Name tags | Menu |
|---|---|---|
| owner | OWNER, DEV, ADMIN, MODERATOR | Owner menu (with the admin pages) and the staff menu |
| dev | DEV | Owner menu and the staff menu |
| admin | ADMIN | Staff menu |
| moderator | MODERATOR | Staff menu |

CONTENT CREATOR, BETA and VIP aren't roles. They're the items `CreatorTag`, `BetaTag` and `VipTag` (in `GillaCatalog_Cosmetics.json`, never sold). Grant them in Game Manager under **Players → the player → Inventory**. VIP also comes with the VIP bundle.

## Set up

1. Put your staff in `STAFF` (above).
2. In Discord: the moderators' channel > Edit Channel > Integrations > Webhooks > New Webhook > Copy Webhook URL. Paste it into `DISCORD_WEBHOOK_URL` at the top of the file (replace `https://discord.com/api/webhooks/REPLACE_ME`). Optionally set `DISCORD_BOT_WEBHOOK_URL` for the bot's reports. Keep the real URL out of the repository.
3. PlayFab Game Manager > your title (the Title ID in `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset`) > Automation > CloudScript (Legacy) > Revisions > Upload new revision: upload the file (or paste it), then **Deploy** that revision (it must be the live one).
4. Title settings > API Features: nothing extra is needed (the functions run as the server).

Without these functions the game logs it once and goes on: nobody is staff, the admin menu says the function isn't on the server, other players' cosmetics aren't checked (everything shows), player reports wait on the headset and bot reports are dropped for that session. In the editor bot reports are only logged unless `GillaBotReport.SendFromEditor` is set.
