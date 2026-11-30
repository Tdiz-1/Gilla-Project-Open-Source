![Gilla Open Source banner](docs/gilla-banner.png)

# Gilla Project Open Source

I reverse engineered Gilla build **479020**, the newest version, and restored it as an editable Unity project. Build 479020 is now the supported build and replaces 462973. I used code from [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source) as a starting point for a few scripts, updated the gameplay code for build 479020, and fixed shader compilation in Unity 6.

The project runs without the original game's auth: players sign in to PlayFab automatically, and in the editor you open your mod menu with **M**.

**This repository only holds this README.** The Unity project is kept in a private repository. Access is invite only, and requests for access aren't accepted.

## New in 479020

- **Sandbox mode.** It has its own lime pod on the yard's west wall, its own lobby and its own leaderboard. The warehouse map is full of things to mess with: dummies, explosives, crates and drums, a split door, and a crusher that snaps the hands and heads it catches. You can also play as the monsters inside the Sandbox.
- **Be The Monster: the Halls.** A new school map. The map vote now picks from four maps.
- **New monsters:** **Rot**, **Crush** and **Paragon** (with heat vision), alongside Robot and the Pickaxe monster. Monsters unlock as you level up, or you can buy them. The Be The Monster lobby's monster shop now has a stand for each monster.
- **Monster skins.** Skin crates come in a daily rotation with four rarities: Common, Rare, Epic and Legendary. A duplicate skin turns into Coins.
- **The big mines update:**
  - A lift from the dig site takes you down to the new **Deep Mines**.
  - The cave is bigger, with water, waterfalls and its own sounds.
  - Two new ores, **Cyanite** and **Emerald**. Giant veins are worth more.
  - New in the bolt shop: the **Obsidian Pickaxe**, the **Tactical Backpack**, and a **Tablet** that shows a map.
  - The Pickaxe monster roams the Deep Mines and can throw its pick.
- **Computer update.** The computer shows the new version (**v65, build 479020**). It has a new **Audio** page for the volume of sounds, music, ambience and voices. The Settings page adds **Menu Punching** (for Punch Menu owners) and a choice of **Shapeshift** button (X or A).
- **Teleport Menu.** A new mod menu add-on, sold on menu stand 3. It's black and neon green and takes you to **Spawn**, the **Backrooms**, the **Caves** or the **Deep Mines**. It only works in the regular game, and not while you're caught or playing a monster.
- **Shop update:**
  - New **Cowboy** and **Nerd** bundles.
  - Stands for **Rot**, **Crush**, **Paragon** and the **Pickaxe** monster.
  - The figures on the stands move.
  - The limited room is rearranged with new busts.
  - New cosmetics and toys, including an apple you can eat and a revolver.
- **The OG Pack is retired.** It's no longer sold, and players who bought it keep it.

## What's included

- **Monsters** that hunt, grab, and tear players apart, with gore: torn-off limbs and heads, wounds, and bodies left behind.
- **Game modes:** **Be The Monster**, where you play as a monster (four maps, now including the Halls), **Don't Splash**, and **Sandbox**.
- **Grabbable objects:**
  - ore (copper, silver, gold, cyanite, emerald);
  - pickaxes (including the Obsidian Pickaxe), backpacks (including the Tactical Backpack) and the Tablet;
  - dynamite, bear traps, eggs, dummies and Sandbox props;
  - torn-off body parts you can pick up and throw.
- **Mining and Bolts:** mine ore in the caves and the Deep Mines, sell it and other items in the recycler for **Bolts**, and spend them in the bolt shop. The stash keeps up to 40 items for next time.
- **Doors** that cut players in two and take off arms caught under them.
- **Staff roles and name tags** checked by the server: owners, devs, admins and moderators get their tags and menus from a PlayFab CloudScript list, and other players only ever see cosmetics and tags an account really owns.
- **A cosmetics shop** paid for with **Coins**. It sells:
  - cosmetics, skins and bundles;
  - the Size Menu, Punch Menu, OP Menu and Teleport Menu add-ons;
  - the monsters for Be The Monster, and monster skin crates.
- **An in-game computer** with pages for joining rooms by code, changing your color, settings (turning, player punching, Punch Menu punching, push to talk, the shapeshift button, LIV cameras), parties, and audio (sounds, music, ambience and voices).
- **Friends and parties.** Friends are saved with your PlayFab account. A party leader can pull the party into their room.
- **LIV camera support** (LIV LCK 1.4.7 with streaming).
- **Desktop controls,** so you can play in the editor without a headset.

## Getting started

1. Install Unity **6000.3.21f1**. Include **Android Build Support** if you plan to build for Quest.
2. Once you've been invited, clone the private project repository and add its folder to Unity Hub. The first import may take a while.
3. Open `Assets/Scenes/Loading.unity` and press **Play**. It loads `Main` on its own.

### Desktop controls

These turn on by themselves when no headset is connected.

| Key | Action |
| --- | --- |
| W A S D | Walk |
| Shift | Sprint |
| Space | Jump |
| Left Ctrl | Crouch |
| Hold right mouse | Look around |
| F | Fly (Space / Ctrl to go up and down) |
| N | Noclip while flying |
| Z | Click mode: left click presses what's under the cursor |
| Left mouse | Grip with both hands (outside click mode) |
| Q / E | Grip left / right hand |
| Mouse side buttons + scroll | Move the left / right hand by hand |
| R | Light the dynamite you're holding |
| M | Open or close the mod menu in front of you (click it with the mouse) |
| Scroll wheel at a shop screen | Scroll through the cosmetics and tabs |

### Building for Meta Quest

1. Switch the build target to **Android** (**File → Build Profiles**).
2. Run **Gilla → Set Up Quest VR** once, then **Gilla → Quest → Apply Quest Performance Settings**. It sets the project up for a smooth game on Quest (IL2CPP, ARM64, Vulkan, ASTC textures, static batching, 4x MSAA, multiview and Meta Quest's GPU savings) and lists every change in the Console and in `GillaQuestSetup.txt`.
3. Build a **release** build (not a development build) with the headset plugged in: **Build And Run**.

## Online setup

Use your own Photon apps and PlayFab title. The original game's backend is not included. Replace the IDs in these files with your own:

| Setting | File | Field |
| --- | --- | --- |
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdFusion` |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdVoice` |
| PlayFab title ID | `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` | `TitleId` |
| LIV tracking ID (optional) | `Assets/Resources/LckSettings.asset` | `TrackingId` |

Players sign in to PlayFab automatically with a device ID. There's no account login screen.

### PlayFab cosmetics and currencies

The game uses PlayFab's **legacy** economy. The switch and currency codes are in `Assets/Resources/GillaEconomySettings.asset`. **Use PlayFab Economy** is on, the catalog version is `Cosmetics`, and the currency codes are `CO` and `BO`.

1. In Game Manager, go to **Economy (Legacy) → Currencies** and create both currencies **before importing the catalog**:

   | Code | Display name | Initial deposit | Recharge rate | Recharge max |
   | --- | --- | ---: | ---: | ---: |
   | `CO` | Coins | 500 | 0 | 0 |
   | `BO` | Bolts | 0 | 0 | 0 |

2. Go to **Economy (Legacy) → Catalogs**, create a catalog named **`Cosmetics`**, and upload `PlayFab/GillaCatalog_Cosmetics.json`. Items are priced in `CO`. The file also holds the monster skins, the skin crates and their drop tables.
3. Go to **Title settings → API Features** and turn on **Allow client to add virtual currency** and **Allow client to subtract virtual currency**. The game adds the Coins and Bolts you earn and takes Bolts in the bolt shop from the client. Shop purchases use `PurchaseItem`, which checks the catalog price.

If you change cosmetics or prices, export a new catalog from the Unity menu **Gilla → PlayFab → Export Legacy Catalog JSON**.

### PlayFab CloudScript (staff, ownership checks, reports)

`PlayFab/CloudScript/gilla_cloudscript.js` runs the server side of the game:

| Function | What it does |
| --- | --- |
| `Publish` | When a player signs in or buys something, writes what their account owns and which staff tags they may wear to their read-only data (only the server can write it). Every other player's game checks cosmetics and tags against it. |
| `Admin` | The owner menu's admin pages: look up a player, give coins or bolts, ban, unban, give or take menus. Owners and devs only. |
| `ModAct` | The staff menu: mute, kick, ban, kick from a room, lift it all. Any staff role. |
| `SkinDupe` | Trades a duplicate monster skin for Coins, depending on its rarity. |
| `reportPlayer`, `botReport` | Post player reports and anything odd the game notices to a Discord webhook. |

1. Put your staff in it (next section).
2. Copy your Discord webhook URL into `DISCORD_WEBHOOK_URL` at the top. You can also set `DISCORD_BOT_WEBHOOK_URL` for the automatic reports. Keep the real URL out of the repository.
3. In Game Manager, go to **Automation → CloudScript (Legacy) → Revisions**, upload the file as a new revision, and **deploy** it.

Until the CloudScript is deployed, nobody is staff, the admin menu says it isn't on the server, and other players' cosmetics aren't checked. See `PlayFab/CloudScript/README.md` for details.

### Staff, menus and name tags

To get the owner menu and the staff menu on your own account:

1. Sign in once by pressing **Play**, then find your PlayFab ID in Game Manager under **Players**.
2. Put that ID in the `owner` list in `gilla_cloudscript.js` (below), then upload and deploy the CloudScript.
3. Press **Play** again. Hold **Y** on the left controller to open your menu, or press **M** in the editor.

Staff roles are lists of PlayFab IDs in the `STAFF` block near the end of `gilla_cloudscript.js`:

```js
var STAFF = {
    owner: ["YOUR_PLAYFAB_ID"],
    dev: [],
    admin: [],
    moderator: ["0123456789ABCDEF", "FEDCBA9876543210"]
};
```

Replace the owner ID that's there with your own PlayFab ID. A player's PlayFab ID is in Game Manager under **Players** (pick the player, then **PlayFab ID**). In game, it's on the owner menu's DEBUG page. Put several IDs in a role to have several of them. Upload and deploy a new revision after changing it.

To add staff without uploading a new revision, go to Game Manager **Content → Title Data → Internal Data** and add a key `GillaStaff` with a JSON value such as `{"admin":["0123456789ABCDEF"],"moderator":["FEDCBA9876543210"]}`. Those IDs are added to the lists in the file. Owners can also give and take the owner menu in game, on the owner menu's **GRANT** page (the **OWNER** toggle).

| Role | Name tags they may wear | Menu |
| --- | --- | --- |
| owner | OWNER, DEV, ADMIN, MODERATOR | Owner menu (mods plus the admin pages), and the staff menu |
| dev | DEV | Owner menu, and the staff menu |
| admin | ADMIN | Staff menu |
| moderator | MODERATOR | Staff menu |

- **CONTENT CREATOR, BETA and VIP** aren't roles. They're items an account owns: grant `CreatorTag`, `BetaTag` or `VipTag` in Game Manager (**Players** → the player → **Inventory**). VIP also comes with the VIP bundle.
- **A name tag can only be worn if the account really has it.** Other players' games check every tag and cosmetic against the list the server published for that account, so a modded game can't force on something it doesn't own.
- **Anyone who isn't staff and uses a staff function, or whose game says it has a staff menu switched on, is banned for 7 days.** The ban goes to your Discord webhook too.
- In the Unity editor you still get the owner menu to test mods, but its admin pages only work for an account on the owner or dev list.


## Project notes

This is a hobby restoration. Some scripts are reconstructed from the compiled build rather than original source, some textures and shaders are approximations of the originals, and some systems still need polish. Bug reports, fixes, and ideas are welcome from anyone with access.
