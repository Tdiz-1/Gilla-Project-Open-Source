<!--
// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
-->

# Gilla Project Open Source

**V93 (build 515899)**

I'm **Tdiz**. This branch, **V93**, brings the project up to **Gilla v93, build 515899**. Everything is **1:1 with the real game and fixed**. The older projects are still on the [V82](https://github.com/Tdiz-1/Gilla-Project-Open-Source/tree/V82) and [V70](https://github.com/Tdiz-1/Gilla-Project-Open-Source/tree/V70) branches.

⭐ **If you like it, please star this repository and [follow me on GitHub](https://github.com/Tdiz-1).** I'll keep it updated as new versions of Gilla come out, and starring is how you'll see the updates.

- **Found a bug?** Report it as an [issue](https://github.com/Tdiz-1/Gilla-Project-Open-Source/issues). I'll look into it and fix what I can.
- **Showing it off?** If anyone asks for the project, send them this link: https://github.com/Tdiz-1/Gilla-Project-Open-Source

## Keep in mind

V93 **hasn't been tested in VR or as a Quest APK yet**, only in the Unity editor. Some things may still need fixing on the headset. This update brings a lot of fixes and new things, so it may come in **several small pushes** while that gets sorted out. Keep an eye on the branch for updates.

## What's new in V93

**Fully open source**
- No Meta sign-in, no anti-cheat and no sign-in checks. Anyone can point the game at their own Photon apps and PlayFab title and make their own project from it.
- Everything is still bought with **PlayFab Coins**: cosmetics, bundles, add-ons, monsters and monster skins.
- The map and content load straight from the project. There are no encrypted bundles, build stamps or build signing.

**New things**
- **Be The Monster win streaks:** a WIN STREAKS board beside the leaderboard, and a RECOVER STREAK stand to buy a lost streak back.
- **PvP:** goals on your HUD during a round, PvP blast cosmetics in the store, and dummies to fight in the solo test.
- **Sandbox room:** a trampoline, a trapdoor over a spike pit and a blender.
- **Basketball** on the school court: it bounces off the floor, rim and backboard, and you can slap it to dribble.
- **Christmas:** the advent calendar, stockings with players' names on them, and snowmen whose heads follow you.
- **Groups:** everyone standing at a computer can go to a public lobby together.
- **Owner-only items:** a forklift, a Glock and a pogo stick.
- **Gore:** heads can be squeezed in a fist, and bodies break into skin pieces.
- The new items are in the catalog (**211 items**), and the CloudScript is updated to match.

**Fixes**
- Thrown items no longer fall in slow motion.
- Occlusion rebaked: nothing disappears in Sandbox or Be The Monster anymore.
- The Sandbox tank's water stays in the tank, and the shark only swims in it.
- The recycler board lists the right prices without overlapping.
- The ape fur shader is fixed.

## What's in it

**Game modes and maps**
- **Be The Monster:** play as a monster and hunt the other players. Four maps (The Plant, Backrooms, The Caves and Halls) and four modes: 1 Monster, Infection (2+ players), Shapeshifter (3+) and 2 Monsters (4+).
- **Server Panel** (Be The Monster lobby, private rooms only): a VIP takes control and picks the map, the mode, the game length, who the monsters are and whether the announcer is on.
- **Sandbox:** a warehouse full of dummies, explosives, crates, drums, a hydraulic press, the Shredder and water balloons, a sandbox room and a PvP zone past the red line.
- **Don't Splash.**

**Monsters**
- Grinner, Robot, Pickaxe, Rot, Crush, Mako, Angel, SKEWER and more, with gore: torn-off limbs and heads, wounds and bodies left behind.
- As a monster you can **climb walls**, crouch (right stick click) and jump (left stick click).
- **Monster skins** from a daily crate, worn from the Gilla Lab's M. SKINS tab.

**Mining**
- The caves and the **Deep Mines**, with copper, silver, gold, cyanite, emerald, ruby, sunstone and giant ore growths.
- Sell ore in the recycler for **Bolts** and spend them in the bolt shop.

**Shop and cosmetics**
- Cosmetics, skins, toys and bundles, all bought with **Coins**.
- Mod menu add-ons: Size, Punch, OP and Teleport menus.

**Everything else**
- An in-game computer: rooms by code, colour, settings, parties and audio.
- Friends and parties, a LIV camera, staff roles and name tags checked by the server.
- Desktop controls for playing without a headset.

## Getting started

1. Install Unity **6000.3.21f1**. Add **Android Build Support** if you want to build for Quest.
2. Clone this repository (it's big, about 8 GB) and add the folder to Unity Hub. The first import takes a while.
3. Open `Assets/Scenes/Loading.unity` and press **Play**.

Out of the box the game connects to **my** servers (my Photon apps and PlayFab title), so you can play right away. To run your own, see [Use your own servers](#use-your-own-servers).

### Desktop controls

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
| Left mouse | Grip with both hands |
| Q / E | Grip with the left / right hand |
| R | Light the dynamite you're holding |
| M | Open or close the mod menu |

### Building for Quest

1. Switch the build target to **Android** (**File → Build Profiles**). The project is already set up for Quest.
2. Plug in the headset and use **Build And Run**, or **Gilla → Build Quest APK**.

## Use your own servers

If you don't change anything, you stay connected to my servers. To use your own, replace these IDs:

| Setting | File | Field |
| --- | --- | --- |
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdFusion` |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdVoice` |
| PlayFab title ID | `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` | `TitleId` |
| LIV tracking ID (optional, for the LIV camera) | `Assets/Resources/LckSettings.asset` | `TrackingId` |

Create the Photon apps (one **Fusion**, one **Voice**) at [photonengine.com](https://www.photonengine.com/) and the PlayFab title at [playfab.com](https://playfab.com/). No sign-in or auth provider is needed on either. Then set up the PlayFab title:

1. **Currencies:** in Game Manager, under **Economy (Legacy) → Currencies**, create these two currencies before importing the catalog:

   | Code | Display name | Initial deposit |
   | --- | --- | ---: |
   | `CO` | Coins | 500 |
   | `BO` | Bolts | 0 |

2. **Catalog:** under **Economy (Legacy) → Catalogs**, create a catalog named **`Cosmetics`** and upload `PlayFab/GillaCatalog_Cosmetics.json`. Coming from V82? Upload it again to add the new items.
3. **API features:** under **Title settings → API Features**:
   - **Uncheck Disable player creation using Client/LoginWithCustomId** (under DISABLE PLAYER CREATIONS). New titles have it checked, and then the game can't sign anyone in.
   - Turn on **Allow client to add virtual currency** and **Allow client to subtract virtual currency**.
4. **CloudScript:** this runs buying, staff, ownership checks, admin tools, reports and the lobby's poll board.
   - Open `PlayFab/CloudScript/gilla_cloudscript.js` and put your PlayFab ID in the `owner` list of the `STAFF` block. Your PlayFab ID is in Game Manager under **Players** after you've pressed Play once.
   - Optionally, set `DISCORD_WEBHOOK_URL` for player reports, `POLL_URL` for the poll board's question, and `CLOSED_LIST_ACCOUNT` for closed room codes. If you set `CLOSED_LIST_ACCOUNT`, put the same ID in `GillaModeration.ClosedListAccount` in `Assets/Scripts/Assembly-CSharp/GillaModeration.cs`.
   - Under **Automation → CloudScript (Legacy) → Revisions**, upload the file and **deploy** it. What changed in the script is in `PlayFab/CloudScript/README.md`.
5. **Your menu:** press **Play** again. Hold **Y** on the left controller (or press **M** in the editor) to open the owner menu.

Staff roles go in the same `STAFF` block. Owners and devs get the owner menu; admins and moderators get the staff menu. The CONTENT CREATOR, BETA and VIP tags are items: grant `CreatorTag`, `BetaTag` or `VipTag` in the player's inventory.

### PlayFab titles made after November 1, 2026

PlayFab doesn't let titles created after November 1, 2026 use the legacy economy: every call answers *"This request is not allowed due to API usage limits for the title"*. The game notices this and switches to PlayFab's **Economy v2** on its own. On a new title, skip steps 1 and 2 above and do this instead:

1. In Unity, open **Gilla → PlayFab → Upload Economy v2 Catalog**. Enter your title ID and secret key (Game Manager → **Title settings → Secret Keys**), then press **Upload**. The key is only used for the upload and isn't saved.
2. Still uncheck **Disable player creation using Client/LoginWithCustomId** (step 3). You don't need the virtual currency settings.
3. Deploy the CloudScript (step 4).
4. To give items by hand, go to **Players → the player → Inventory (V2)** and add them by Friendly ID, for example `PartyHat`, `CO` or a bundle like `Cowboy`.

To try Economy v2 on an older title, set **Economy** to **V2Only** in `Assets/Resources/GillaEconomySettings.asset`. More details are in `PlayFab/README.md`.

## Notes

- **Bakery isn't included.** It's a paid Asset Store package; only the runtime scripts the scenes need are here. The baked lighting is included and works without it; you only need your own copy of Bakery to rebake the lighting.
- A few scripts started from code in [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source).
- Fan-made and not affiliated with Gilla's developers.
- Full credits, and what in this project belongs to others, are in [CREDITS.md](CREDITS.md).

Made by **Tdiz**. ⭐ Star the repo and [follow me](https://github.com/Tdiz-1) for updates.
