![Gilla Open Source banner](docs/gilla-banner.png)

# Gilla Project Open Source

I reverse engineered Gilla build **462973**, the last build before asset encryption, and restored it as an editable Unity project. I used code from [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source) as a starting point for a few scripts, updated the gameplay code for build 462973, and fixed shader compilation in Unity 6.

**This repository only holds this README.** The Unity project is kept in a private repository and shared by invite only. To ask for access, open an issue here.

## What's included

- **Monsters** that hunt, grab, and tear players apart, with gore: torn-off limbs and heads, wounds, and bodies left behind.
- **Game modes:** **Be The Monster**, where you play as a monster, and **Don't Splash**.
- **Grabbable objects:** ore (copper, silver, gold), pickaxes, dynamite, bear traps, eggs, backpacks, dummies, and torn-off body parts you can pick up and throw.
- **Mining and Bolts:** mine ore, sell it and other items in the recycler for **Bolts**, and spend them in the bolt shop. The stash keeps up to 40 items for next time.
- **Doors** that crush players, sever arms, and cut players in two.
- **A cosmetics shop** paid for with **Coins**. It sells cosmetics, skins, bundles, the Size Menu, Punch Menu, and OP Menu add-ons, and the monsters for Be The Monster.
- **An in-game computer** with pages for joining rooms by code, changing your color, settings (turning, voices, push to talk, player punching, LIV cameras), music, and parties.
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

2. Go to **Economy (Legacy) → Catalogs**, create a catalog named **`Cosmetics`**, and upload `PlayFab/GillaCatalog_Cosmetics.json`. Items are priced in `CO`.
3. Go to **Title settings → API Features** and turn on **Allow client to add virtual currency** and **Allow client to subtract virtual currency**. The game adds the Coins and Bolts you earn and takes Bolts in the bolt shop from the client. Shop purchases use `PurchaseItem`, which checks the catalog price.

If you change cosmetics or prices, export a new catalog from the Unity menu **Gilla → PlayFab → Export Legacy Catalog JSON**.

### PlayFab CloudScript (reports)

`PlayFab/CloudScript/gilla_cloudscript.js` has two functions, `reportPlayer` and `botReport`. They post player reports and anything odd the game notices to a Discord webhook.

1. Copy your Discord webhook URL into `DISCORD_WEBHOOK_URL` at the top of a **private copy** of the file. You can also set `DISCORD_BOT_WEBHOOK_URL` for the automatic reports. Keep the real URL out of the repository.
2. In Game Manager, go to **Automation → CloudScript (Legacy) → Revisions**, upload the file as a new revision, and **deploy** it.

The CloudScript is only for reports. The shop and Bolts only need the currency and catalog setup above. See `PlayFab/CloudScript/README.md` for details.

## Project notes

This is a hobby restoration. Some scripts are reconstructed from the compiled build rather than original source, some textures and shaders are approximations of the originals, and some systems still need polish. Bug reports, fixes, and ideas are welcome from anyone with access.
