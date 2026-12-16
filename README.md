# Gilla Project Open Source

> 🎄 **Coming soon — Gilla V82 (build 487427)**
>
> I’m bringing Gilla’s first Christmas update to this Unity project. The version you can download here is still **V70 (build 481502)**.

I’m **Tdiz**. I decrypted Gilla V70 and restored it as a Unity project with updated scripts, shader fixes, working cosmetics, and PlayFab integration. It connects to my custom servers by default.

## Found a bug or something that feels off?

This project **isn’t a perfect 1:1 match** for the original Gilla. If something is broken, missing, or different from the original, please [open a GitHub issue](https://github.com/Tdiz-1/Gilla-Project-Open-Source/issues/new). Even small details like a misplaced prop or a monster ability that feels different are worth reporting.

A few details will help me reproduce the issue.

- Which build you played and whether you were on desktop or Quest.
- Where it happened and how to reproduce it.
- What happened here and what happens in the original game on the same build.
- A screenshot or short clip if you have one.

I’ll look into each report and use your feedback to fix bugs and bring the project closer to the original.

**Quest testing is still pending.** I haven’t tested this build on a headset yet, so you may run into issues in VR.

⭐ If you like the project, star this repository and [follow me on GitHub](https://github.com/Tdiz-1). If someone asks for the project, share [the repository](https://github.com/Tdiz-1/Gilla-Project-Open-Source) so they can always find the latest release.

## What’s in V70

### Game modes and maps

- **Be The Monster** lets you play as a monster and hunt the other players. Choose from four maps (The Plant, Backrooms, The Caves, and Halls) and four modes (1 Monster, Infection for 2+ players, Shapeshifter for 3+, and 2 Monsters for 4+).
- **Server Panel** is available in private Be The Monster lobbies. A VIP can pick the map, mode, round length (1 to 30 minutes), monsters, and whether the announcer is on. When nobody is in control, rounds go back to voting.
- **Sandbox** takes place in a warehouse with dummies, explosives, crates, drums, a hydraulic press, and a separate room for the dummy pads.
  - Cross the red line to enter the **PvP zone**.
  - Throw props, dummies, or bodies into the **Shredder**, or climb in yourself. The pieces ride out on the conveyor belt.
  - Grab **water balloons** from the splash bucket.
- **Don’t Splash** is also included.

### Monsters

- Play as Grinner, Robot, Pickaxe, Rot, Crush, Mako, Angel, and more. Gore effects include torn-off limbs and heads, wounds, and bodies left behind.
- The Robot’s saw cuts on contact, and Crush’s fist breaks bodies into chunks.
- Monsters can **climb walls**, crouch (click the right stick), and jump (click the left stick). The Pickaxe monster’s pick sticks into walls and can hold and pry apes.
- Get **monster skins** from the daily crate and equip them in the Gilla Lab’s **MONSTERS** tab.

### Mining

- Explore the caves and take the lift down to the **Deep Mines** to find copper, silver, gold, cyanite, emerald, and giant ore growths.
- Sell ore in the recycler for **Bolts**. The bolt shop sells the Obsidian Pickaxe, Tactical Backpack, and Tablet.

### Shop and cosmetics

- Spend **Coins** on cosmetics, skins, toys, and bundles, including Cowboy, Nerd, Boss, and VIP.
- Equip hand and mouth cosmetics, including tongues, teeth, and pacifiers.
- Mod menu add-ons include Size, Punch, OP, and Teleport.

### Other features

- Doors that cut players in two and tear off arms.
- An in-game computer for room codes, colour, settings, parties, and audio.
- Friends and parties.
- A LIV camera that follows you between lobbies.
- Staff roles and name tags checked by the server.
- Desktop controls for playing without a headset.
- Performance tuning for Quest.

## Getting started

1. Install Unity **6000.3.21f1**. Add **Android Build Support** if you want to build for Quest.
2. Clone this repository (about 5 GB) and add the folder to Unity Hub. The first import takes a while.
3. Open `Assets/Scenes/Loading.unity` and press **Play**.

The game uses my Photon apps and PlayFab title by default. You can play right away or [set up your own servers](#use-your-own-servers).

### Desktop controls

| Key | Action |
| --- | --- |
| W A S D | Walk |
| Shift | Sprint |
| Space | Jump |
| Left Ctrl | Crouch |
| Hold right mouse | Look around |
| F | Toggle flight. Use Space to go up and Ctrl to go down. |
| N | Toggle noclip while flying |
| Z | Toggle click mode. Left-click to press what’s under the cursor. |
| Left mouse | Grip with both hands |
| Q / E | Grip with the left / right hand |
| R | Light the dynamite you’re holding |
| M | Open or close the mod menu |

### Building for Quest

1. Open **File → Build Profiles** and switch the build target to **Android**. The project is already configured for Quest.
2. Plug in the headset and use **Build And Run** or **Gilla → Build Quest APK**.

## Use your own servers

Create one **Fusion** app and one **Voice** app at [Photon](https://www.photonengine.com/) and a title at [PlayFab](https://playfab.com/). Replace the default IDs in the following files.

| Setting | File | Field |
| --- | --- | --- |
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdFusion` |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdVoice` |
| PlayFab title ID | `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` | `TitleId` |
| LIV tracking ID (optional, for the LIV camera) | `Assets/Resources/LckSettings.asset` | `TrackingId` |

If you created your PlayFab title after November 1, 2026, skip the legacy economy setup and go to [Economy v2](#economy-v2).

### Legacy economy

1. **Create the currencies.** In Game Manager, go to **Economy (Legacy) → Currencies** and add both currencies before importing the catalog.

   | Code | Display name | Initial deposit |
   | --- | --- | ---: |
   | `CO` | Coins | 500 |
   | `BO` | Bolts | 0 |

2. **Import the catalog.** Under **Economy (Legacy) → Catalogs**, create a catalog named `Cosmetics` and upload `PlayFab/GillaCatalog_Cosmetics.json`.
3. **Configure API access.** Under **Title settings → API Features**, make these changes.
   - Under **DISABLE PLAYER CREATIONS**, uncheck **Disable player creation using Client/LoginWithCustomId** so new players can sign in.
   - Enable **Allow client to add virtual currency** and **Allow client to subtract virtual currency**.
4. [Deploy CloudScript](#deploy-cloudscript) to set up staff roles, ownership checks, admin tools, and player reports.

### Economy v2

PlayFab titles created after November 1, 2026 can’t use the legacy economy. If legacy calls return *“This request is not allowed due to API usage limits for the title”*, the game automatically switches to **Economy v2**.

1. In Unity, open **Gilla → PlayFab → Upload Economy v2 Catalog**. Enter your title ID and secret key from **Game Manager → Title settings → Secret Keys**, then press **Upload**. The uploader uses the key for this upload only and doesn’t save it. It enables Economy v2 and adds Coins (`CO`), Bolts (`BO`), and every cosmetic, add-on, monster, skin, and bundle. Each item’s Friendly ID matches its item ID.
2. Under **Title settings → API Features**, uncheck **Disable player creation using Client/LoginWithCustomId**. You can leave the virtual currency settings alone.
3. [Deploy CloudScript](#deploy-cloudscript). In Economy v2, CloudScript gives new players 500 starting Coins and awards the Coins and Bolts they earn.
4. To grant items manually, go to **Players → the player → Inventory (V2)** and add items by Friendly ID, such as `PartyHat`, `CO`, or the `Cowboy` bundle.

In Economy v2, the game rolls skin crates and only grants skins you don’t already own. To try Economy v2 on an older title, set **Economy** to **V2Only** in `Assets/Resources/GillaEconomySettings.asset`. See [the PlayFab guide](PlayFab/README.md) for more details.

### Deploy CloudScript

1. Press **Play** once and find your PlayFab ID under **Players** in Game Manager.
2. Open `PlayFab/CloudScript/gilla_cloudscript.js` and replace `YOUR_PLAYFAB_ID` in the `STAFF` block with your ID.
3. Optionally, set `DISCORD_WEBHOOK_URL` to a Discord webhook URL for player reports.
4. Under **Automation → CloudScript (Legacy) → Revisions**, upload the file and **deploy** it. See [the CloudScript guide](PlayFab/CloudScript/README.md) for more details.
5. Press **Play** again. Hold **Y** on the left controller or press **M** in the editor to open the owner menu.

Add staff roles in the same `STAFF` block. Owners and developers get the owner menu. Admins and moderators get the staff menu. To give a player the **CONTENT CREATOR**, **BETA**, or **VIP** tag, grant `CreatorTag`, `BetaTag`, or `VipTag` in their inventory.

## Notes

- **Bakery isn’t included.** The baked lighting is included and works without it. You only need your own copy of the paid Bakery Asset Store package to rebake the lighting.
- A few scripts started from code in [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source).
- This is a fan-made project with no affiliation with Gilla’s developers.

Made by **Tdiz**.
