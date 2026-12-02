![Gilla Open Source banner](docs/gilla-banner.png)

# Gilla Project Open Source

I'm **Tdiz**. I decrypted **Gilla build 481502 (v70)**, the newest released version of Gilla, and turned it into a fully working Unity project. This is the project's first release on GitHub.

⭐ **If you like it, please star this repository and [follow me on GitHub](https://github.com/Tdiz-1).** I'll keep it updated as new versions of Gilla come out, and starring is how you'll see the updates.

- **Found a bug?** Report it as an [issue](https://github.com/Tdiz-1/Gilla-Project-Open-Source/issues).
- **Showing it off?** If anyone asks for the project, send them this link: https://github.com/Tdiz-1/Gilla-Project-Open-Source
- **Not tested on a headset yet.** It should work on Quest, but there may be issues in VR.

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
- Grinner, Robot, Pickaxe, Rot, Crush, Mako, Angel and more, with gore: torn-off limbs and heads, wounds and bodies left behind.
- The Robot's saw cuts on contact, and Crush's fist breaks bodies into chunks.
- As a monster you can **climb walls**, crouch (right stick click) and jump (left stick click). The Pickaxe monster's pick sticks into walls and can hold and pry apes.
- **Monster skins** from a daily crate, worn from the Gilla Lab's MONSTERS tab.

**Mining**
- The caves and the **Deep Mines** (down the lift), with copper, silver, gold, cyanite, emerald and giant ore growths.
- Sell ore in the recycler for **Bolts** and spend them in the bolt shop: the Obsidian Pickaxe, the Tactical Backpack and the Tablet.

**Shop and cosmetics**
- Cosmetics, skins, toys and bundles bought with **Coins**, including the Cowboy, Nerd, Boss and VIP bundles. The mouth (tongue, teeth, pacifier and more) and hand cosmetics can be worn.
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
2. Clone this repository (it's big, about 5 GB) and add the folder to Unity Hub. The first import takes a while.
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

Create the Photon apps (one **Fusion**, one **Voice**) at [photonengine.com](https://www.photonengine.com/) and the PlayFab title at [playfab.com](https://playfab.com/). Then set up the PlayFab title:

1. **Currencies:** in Game Manager, under **Economy (Legacy) → Currencies**, create these two currencies before importing the catalog:

   | Code | Display name | Initial deposit |
   | --- | --- | ---: |
   | `CO` | Coins | 500 |
   | `BO` | Bolts | 0 |

2. **Catalog:** under **Economy (Legacy) → Catalogs**, create a catalog named **`Cosmetics`** and upload `PlayFab/GillaCatalog_Cosmetics.json`.
3. **API features:** under **Title settings → API Features**:
   - **Uncheck Disable player creation using Client/LoginWithCustomId** (under DISABLE PLAYER CREATIONS). New titles have it checked, and then the game can't sign anyone in, so no players show up in your title.
   - Turn on **Allow client to add virtual currency** and **Allow client to subtract virtual currency**.
4. **CloudScript:** this runs staff, ownership checks, admin tools and reports.
   - Open `PlayFab/CloudScript/gilla_cloudscript.js` and put your PlayFab ID in place of `YOUR_PLAYFAB_ID` in the `STAFF` block. Your PlayFab ID is in Game Manager under **Players** after you've pressed Play once.
   - Optionally, paste a Discord webhook URL into `DISCORD_WEBHOOK_URL` for player reports.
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

- **Bakery isn't included.** It's a paid Asset Store package. The baked lighting is included and works without it; you only need your own copy of Bakery to rebake the lighting.
- A few scripts started from code in [stripesvr/Gilla-Open-Source](https://github.com/stripesvr/Gilla-Open-Source).
- Fan-made and not affiliated with Gilla's developers.

Made by **Tdiz**. ⭐ Star the repo and [follow me](https://github.com/Tdiz-1) for updates.
