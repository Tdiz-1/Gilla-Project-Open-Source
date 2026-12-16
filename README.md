<!--
// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.
-->
![Gilla Open Source banner](docs/gilla-banner.png)

# Gilla Project Open Source

🎄 **V82 (build 487427): Gilla's Christmas Update**

I'm **Tdiz**. I decrypted **Gilla build 481502 (v70)** and turned it into a fully working Unity project. This branch, **V82**, brings it up to Gilla's first Christmas update, **build 487427**. The v70 project is still on the [V70 branch](https://github.com/Tdiz-1/Gilla-Project-Open-Source/tree/V70).

⭐ **If you like it, please star this repository and [follow me on GitHub](https://github.com/Tdiz-1).** I'll keep it updated as new versions of Gilla come out, and starring is how you'll see the updates.

- **Download the Quest APK** from the [V82 release](https://github.com/Tdiz-1/Gilla-Project-Open-Source/releases/tag/v82-487427).
- **Found a bug?** Report it as an [issue](https://github.com/Tdiz-1/Gilla-Project-Open-Source/issues). I'll look into it and fix what I can.
- **Showing it off?** If anyone asks for the project, send them this link: https://github.com/Tdiz-1/Gilla-Project-Open-Source

## Read this first

**This isn't 1:1 with the real game yet, and it's still being worked on.**

- **Lighting:** the Christmas update's lighting is 1:1, but only in **Play mode**. In Unity's Scene view it can look wrong or bad. Press **Play** to see the real lighting.
- **Gore:** still has some issues.
- **Performance:** tested on Quest 3. From what we know it runs smoothly, with a small drop here and there that you'll hardly notice.

## What's new in V82

**Christmas**
- Winter dressing on the main map: snow, Christmas trees, presents, wreaths, strings of twinkling lights, frosted windows and warm, cosy spawn rooms, lit with the Christmas update's own lighting.
- A snowy Christmas loading screen with a Christmas title picture and a Christmas intro sound that plays once.
- **Snowballs:** grip a hand in the snow to scoop one, keep gripping to pack it bigger, then swing and let go to throw it.
- **Hot cocoa:** grab a mug from the break room counter and lift it to your mouth to sip.
- **21 Christmas cosmetics** and the **Santa, Snowman and Elf bundles**: the Santa jacket, hat and beard, the snowman hat, carrot nose and suit, the elf hat, ears and tunic, a candy cane, antlers, Rudolph's nose, a penguin hat, a snow globe head, a tree hat, a gift box, a ginger house, an ice block, tangled lights, a light sweater and a gingerbread man. Christmas items are only on sale in the Christmas season; anything you buy stays yours.

**SKEWER, a new monster**
- Hold the trigger to bring out its blades. Stab apes and carry them on a blade. A stab alone doesn't kill.
- A stabbed player is stuck where the blade went in: their body and hands are locked in place and only their head moves. They slowly slide along the blade: aim it down and they slide off, aim it up and they slide further on. Turn the blade and they turn with it.
- Swing to chop, or stab with both blades and pull them apart to tear.
- Dummies on a blade hang limp, like a ragdoll.
- Buy it on the monster stands or get it free at level 100. It has a stand in the Sandbox warehouse.

**Monsters and gore**
- **Robot:** the saw keeps cutting for as long as it's in someone, bodies too, and cuts exactly where it goes through, right down to a finger. An arm or hand that's been cut off can't be used. The Robot climbs with its saw out, and its fingers bend the right way.
- **Crush:** the hammer breaks bodies where it lands, dead ones too, once a swing.
- **Pickaxe:** the pick hooks walls better (jump, hook a wall, climb and push off). Throw it with the trigger or by letting go of the grip mid-swing, draw scratch lines on players with its tip, and a hard stab leaves a wound like a punch.
- Bodies can be cut again and again.
- Wounds, holes, cut and torn limbs and blood are dark red like the original game's, not salmon pink, and torn shoulders show the bone.
- No more pink materials when you die.
- Gore reuses its blood and chunk effects instead of making new ones for every hit, so big fights stay smoother.

**Be The Monster**
- Each map vote offers three of the four maps, picked at random, then the mode.
- Monster skins have their own **M. SKINS** tab in the Gilla Lab.

**Sandbox**
- The leaderboard shows how many **dummies** and **players** each player has killed as a monster, instead of their level.

**Settings and fixes**
- Voice chat can be turned off on the computer's SETTINGS page.
- No more sliding like you're on ice after you stop.
- Cosmetic stands animate properly, and held toys sit right in the hand.
- Runs at 72 Hz on Quest, like the original, and lightmaps nothing uses are left out of the build.

**For developers**
- If you run your own servers, re-upload the catalog (or rerun the Economy v2 upload) for the 25 new items and deploy the updated CloudScript. See [Use your own servers](#use-your-own-servers).
- **Gilla → Discord Presence** shows that you're working on the project in Discord while the editor is open (optional; it needs your own Discord app ID).
- The Christmas lobby's steam, vines and mist are now a prefab (`Assets/Xmas/Prefabs/AirFX.prefab`), which keeps `Main.unity` under GitHub's 100 MB file limit.

## What's in it

**Game modes and maps**
- **Be The Monster:** play as a monster and hunt the other players. Four maps (The Plant, Backrooms, The Caves and Halls) and four modes: 1 Monster, Infection (2+ players), Shapeshifter (3+) and 2 Monsters (4+).
- **Server Panel** (Be The Monster lobby, private rooms only): a VIP takes control and picks the map, the mode, the game length (1 to 30 minutes), who the monsters are and whether the announcer is on. With nobody in control, rounds go back to voting.
- **Sandbox:**
  - A warehouse full of dummies, explosives, crates, drums and a hydraulic press, with a separate room for the dummy pads.
  - A PvP zone past the red line.
  - The **Shredder**: throw in props, dummies or bodies, or climb in yourself, and the pieces ride its conveyor belt out.
  - **Water balloons** from the splash bucket.
- **Don't Splash.**

**Monsters**
- Grinner, Robot, Pickaxe, Rot, Crush, Mako, Angel, SKEWER and more, with gore: torn-off limbs and heads, wounds and bodies left behind.
- The Robot's saw cuts on contact, Crush's fist breaks bodies into chunks and SKEWER carries apes on its blades.
- As a monster you can **climb walls**, crouch (right stick click) and jump (left stick click). The Pickaxe monster's pick sticks into walls and can hold and pry apes.
- **Monster skins** from a daily crate, worn from the Gilla Lab's M. SKINS tab.

**Mining**
- The caves and the **Deep Mines** (down the lift), with copper, silver, gold, cyanite, emerald and giant ore growths.
- Sell ore in the recycler for **Bolts** and spend them in the bolt shop: the Obsidian Pickaxe, the Tactical Backpack and the Tablet.

**Shop and cosmetics**
- Cosmetics, skins, toys and bundles bought with **Coins**, including the Cowboy, Nerd, Boss and VIP bundles and the Christmas bundles. The mouth (tongue, teeth, pacifier and more) and hand cosmetics can be worn.
- Mod menu add-ons: Size, Punch, OP and Teleport menus.

**Everything else**
- Doors that cut players in two and tear off arms.
- An in-game computer: rooms by code, colour, settings, parties and audio.
- Friends and parties.
- A LIV camera that follows you between lobbies.
- Staff roles and name tags checked by the server.
- Desktop controls for playing without a headset.
- Tuned to run on Quest.

## Getting started

1. Install Unity **6000.3.21f1**. Add **Android Build Support** if you want to build for Quest.
2. Clone this repository (it's big, about 7 GB) and add the folder to Unity Hub. The first import takes a while.
3. Open `Assets/Scenes/Loading.unity` and press **Play**. Remember: the lighting is only right in Play mode.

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

Just want to play? Install the APK from the [V82 release](https://github.com/Tdiz-1/Gilla-Project-Open-Source/releases/tag/v82-487427) with [SideQuest](https://sidequestvr.com/) or `adb install Gilla.apk`.

## Use your own servers

If you don't change anything, you stay connected to my servers. To use your own, replace these IDs:

| Setting | File | Field |
| --- | --- | --- |
| Photon Fusion app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdFusion` |
| Photon Voice app ID | `Assets/Resources/PhotonAppSettings.asset` | `AppIdVoice` |
| PlayFab title ID | `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset` | `TitleId` |
| LIV tracking ID (optional, for the LIV camera) | `Assets/Resources/LckSettings.asset` | `TrackingId` |

Create the Photon apps (one **Fusion**, one **Voice**) at [photonengine.com](https://www.photonengine.com/) and the PlayFab title at [playfab.com](https://playfab.com/). Then set up the PlayFab title:

1. **Currencies:** in Game Manager, under **Economy (Legacy) → Currencies**, create these two currencies before importing the catalog:

   | Code | Display name | Initial deposit |
   | --- | --- | ---: |
   | `CO` | Coins | 500 |
   | `BO` | Bolts | 0 |

2. **Catalog:** under **Economy (Legacy) → Catalogs**, create a catalog named **`Cosmetics`** and upload `PlayFab/GillaCatalog_Cosmetics.json`. Coming from V70? Upload it again to add the 25 Christmas items.
3. **API features:** under **Title settings → API Features**:
   - **Uncheck Disable player creation using Client/LoginWithCustomId** (under DISABLE PLAYER CREATIONS). New titles have it checked, and then the game can't sign anyone in, so no players show up in your title.
   - Turn on **Allow client to add virtual currency** and **Allow client to subtract virtual currency**.
4. **CloudScript:** this runs staff, ownership checks, admin tools, reports and the lobby's poll board.
   - Open `PlayFab/CloudScript/gilla_cloudscript.js` and put your PlayFab ID in place of `YOUR_PLAYFAB_ID` in the `STAFF` block. Your PlayFab ID is in Game Manager under **Players** after you've pressed Play once.
   - Optionally, paste a Discord webhook URL into `DISCORD_WEBHOOK_URL` for player reports, and point `POLL_URL` at your own paste for the poll board's question.
   - Under **Automation → CloudScript (Legacy) → Revisions**, upload the file and **deploy** it. More details are in `PlayFab/CloudScript/README.md`.
5. **Your menu:** press **Play** again. Hold **Y** on the left controller (or press **M** in the editor) to open the owner menu.

Staff roles go in the same `STAFF` block. Owners and devs get the owner menu; admins and moderators get the staff menu. The CONTENT CREATOR, BETA and VIP tags are items: grant `CreatorTag`, `BetaTag` or `VipTag` in the player's inventory.

### PlayFab titles made after November 1, 2026

PlayFab doesn't let titles created after November 1, 2026 use the legacy economy: every call answers *"This request is not allowed due to API usage limits for the title"*, so cosmetics and coins never load. The game notices this and switches to PlayFab's **Economy v2** on its own. On a new title, skip steps 1 and 2 above and do this instead:

1. In Unity, open **Gilla → PlayFab → Upload Economy v2 Catalog**. Enter your title ID and secret key (Game Manager → **Title settings → Secret Keys**), then press **Upload**. The key is only used for the upload and isn't saved. This turns Economy v2 on and adds Coins (`CO`), Bolts (`BO`) and every cosmetic, add-on, monster, skin and bundle. Each item's Friendly ID is its item id.
2. Still uncheck **Disable player creation using Client/LoginWithCustomId** (step 3). You don't need the virtual currency settings.
3. Deploy the CloudScript (step 4). In Economy v2 it gives new players their 500 starting Coins and adds the Coins and Bolts they earn.
4. To give items by hand, go to **Players → the player → Inventory (V2)** and add them by Friendly ID, for example `PartyHat`, `CO` or a bundle like `Cowboy`.

In Economy v2, skin crates are rolled by the game and only give skins you don't have yet. More details are in `PlayFab/README.md`. To try Economy v2 on an older title, set **Economy** to **V2Only** in `Assets/Resources/GillaEconomySettings.asset`.

## Notes

- **Bakery isn't included.** It's a paid Asset Store package; only the runtime scripts the scenes need are here. The baked lighting is included and works without it; you only need your own copy of Bakery to rebake the lighting.
- **The Christmas update's lighting is put on when the game runs**, which is why it's only 1:1 in Play mode. The Scene view shows the project's own baked lighting.
- A few scripts started from code in [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source).
- Fan-made and not affiliated with Gilla's developers.
- Full credits, and what in this project belongs to others, are in [CREDITS.md](CREDITS.md).

Made by **Tdiz**. ⭐ Star the repo and [follow me](https://github.com/Tdiz-1) for updates.
