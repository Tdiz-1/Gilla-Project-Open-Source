// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only (not part of the game). Writes the PlayFab *legacy* economy catalog for the test project's PlayFab
// economy (GillaEconomy), in the same layout PlayFab's Game Manager exports/imports (Economy (Legacy) > Catalogs >
// Upload JSON). Items come straight from the game's own data, so names and prices match what the shops show:
//   - every cosmetic in Resources/CosmeticCatalog (ItemClass = its slot, price = its coin price; retired ones and
//     ones only worn with a skin have no price, so they only come in bundles)
//   - every bundle (its contents, its name tag, its bonus coins; former Meta add-ons at their coin price, no SKUs)
//   - the mod-menu add-ons (SizeMenu / PunchMenu / OPMenu / TeleportMenu) at their coin prices
//   - the monster skins (GillaSkinCatalog: never sold alone) and each monster's skin crate (a consumable container
//     opening on its drop table, weighted by rarity: GillaMonsterSkins), with the drop tables
// Output: <project>/PlayFab/GillaCatalog_<version>.json and <project>/PlayFab/README.md (title setup steps).
// The same items go to Economy v2 (titles made after Nov 1 2026) with GillaPlayFabEconomyV2 (Collect).
// Menu: Gilla > PlayFab > Export Legacy Catalog JSON   |  batch: -executeMethod GillaPlayFabCatalogExport.ExportBatch
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class GillaPlayFabCatalogExport
{
    // The starting coins (Coins starts a new player at 500: PlayerPrefs "Gilla.Coins" default).
    private const int StartingCoins = 500;
    [MenuItem("Gilla/PlayFab/Export Legacy Catalog JSON")]
    public static void ExportMenu()
    {
        string path = Export(out string summary);
        Debug.Log("[GillaPlayFab] " + summary + "\n" + path);
        EditorUtility.RevealInFinder(path);
    }

    public static void ExportBatch()
    {
        string path = Export(out string summary);
        Debug.Log("GILLACATALOG DONE " + summary + " -> " + path);
        EditorApplication.Exit(0);
    }

    public class Item
    {
        public string id, cls, name;
        public string monster, rarity;    // monster skins and skin crates
        public int? price;                // null = not for sale on its own
        public List<string> bundled;      // bundles only
        public int bundleCoins;
        public string customData;         // JSON text or null
        public string table;              // containers only: the drop table it opens on
    }

    /// <summary>Everything the catalog holds, as the game's own data says (GillaPlayFabEconomyV2 uploads it).</summary>
    public class Collected
    {
        public List<Item> items;
        public string version, coin, bolt;
    }

    public static Collected Collect()
    {
        Export(out _, out Collected got, false);
        return got;
    }

    public static string Export(out string summary)
    {
        return Export(out summary, out _, true);
    }

    static string Export(out string summary, out Collected got, bool write)
    {
        var settings = Resources.Load<GillaEconomySettings>("GillaEconomySettings");
        string version = settings != null ? settings.catalogVersion : "Cosmetics";
        string coin = settings != null ? settings.coinCurrency : "CO";
        string bolt = settings != null ? settings.boltCurrency : "BO";
        CosmeticCatalog catalog = CosmeticCatalog.Get();
        var items = new List<Item>();
        var seen = new HashSet<string>();
        int sale = 0, unpriced = 0;

        if (catalog != null && catalog.cosmetics != null)
        {
            foreach (CosmeticCatalog.Entry e in catalog.cosmetics)
            {
                if (e == null || string.IsNullOrEmpty(e.name) || !seen.Add(e.name)) continue;
                bool forSale = !e.retired && string.IsNullOrEmpty(e.wornWith) && e.price > 0;
                items.Add(new Item { id = e.name, cls = e.slot.ToString(), name = string.IsNullOrEmpty(e.label) ? e.name : e.label, price = forSale ? e.price : (int?)null });
                if (forSale) sale++; else unpriced++;
            }
        }

        // Mod-menu add-ons (sold for real money by the original; coins here).
        foreach (string sku in new[] { GillaPurchases.SizeSku, GillaPurchases.PunchSku, GillaPurchases.OpSku, GillaPurchases.TeleportSku })
        {
            string id = ModMenuAccess.ItemOf(sku);
            if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
            items.Add(new Item { id = id, cls = "Addon", name = id, price = GillaPurchases.CoinPrice(sku) });
        }

        // Monsters sold on the stands (real money in the original; coins here). Item ids: MonsterChoice.ItemFor.
        foreach (string monsterSku in MonsterChoice.AllSkus)
        {
            string monsterName = MonsterChoice.ForSku(monsterSku);
            string id = MonsterChoice.ItemFor(monsterName);
            if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
            int price = GillaPurchases.CoinPrice(monsterSku);
            items.Add(new Item { id = id, cls = "Monster", name = (monsterName ?? id).ToUpperInvariant(), price = price > 0 ? price : (int?)null });
        }

        // Bundles (current + retired ones if the catalog keeps a separate list).
        var bundles = new List<KeyValuePair<CosmeticCatalog.Bundle, bool>>();
        if (catalog != null && catalog.bundles != null) bundles.AddRange(catalog.bundles.Where(b => b != null).Select(b => new KeyValuePair<CosmeticCatalog.Bundle, bool>(b, false)));
        FieldInfo retiredField = typeof(CosmeticCatalog).GetField("retiredBundles", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (catalog != null && retiredField != null && retiredField.GetValue(catalog) is System.Collections.IEnumerable retired)
            foreach (object o in retired) if (o is CosmeticCatalog.Bundle rb) bundles.Add(new KeyValuePair<CosmeticCatalog.Bundle, bool>(rb, true));

        var tagItems = new List<Item>();
        var bundleItems = new List<Item>();
        foreach (var kv in bundles)
        {
            CosmeticCatalog.Bundle b = kv.Key;
            if (string.IsNullOrEmpty(b.name) || !seen.Add(b.name)) continue;
            var contents = new List<string>();
            if (b.items != null) foreach (string n in b.items) if (!string.IsNullOrEmpty(n) && !contents.Contains(n)) contents.Add(n);
            // pieces only worn with a skin in this bundle come with it too
            if (catalog != null && catalog.cosmetics != null)
                foreach (var e in catalog.cosmetics)
                    if (e != null && !string.IsNullOrEmpty(e.wornWith) && contents.Contains(e.wornWith) && !contents.Contains(e.name)) contents.Add(e.name);
            if (!string.IsNullOrEmpty(b.tag))
            {
                if (seen.Add(b.tag)) tagItems.Add(new Item { id = b.tag, cls = "NameTag", name = b.tag, price = null });
                contents.Add(b.tag);
            }
            int price = GillaEconomy.BundlePrice(b);
            bundleItems.Add(new Item
            {
                id = b.name, cls = "Bundle", name = string.IsNullOrEmpty(b.label) ? b.name : b.label,
                price = kv.Value || price <= 0 ? (int?)null : price, bundled = contents, bundleCoins = Mathf.Max(b.coins, 0),
            });
        }
        // The name tags an account owns as an item (granted in Game Manager, never sold): CONTENT CREATOR, BETA,
        // VIP. The staff tags (OWNER, DEV, MODERATOR, ADMIN) are the CloudScript's STAFF lists, not items.
        foreach (string tag in new[] { "CreatorTag", "BetaTag", "VipTag" })
        {
            if (seen.Add(tag)) tagItems.Add(new Item { id = tag, cls = "NameTag", name = tag, price = null });
        }
        items.AddRange(tagItems);
        items.AddRange(bundleItems);

        // Monster skins (only ever out of a crate) and the crates (GillaMonsterSkins), with their drop tables.
        var tables = new List<KeyValuePair<string, List<KeyValuePair<string, int>>>>();
        int skinCount = 0;
        foreach (string monster in GillaMonsterSkins.CrateMonsters())
        {
            var nodes = new List<KeyValuePair<string, int>>();
            foreach (GillaSkinCatalog.Skin skin in GillaMonsterSkins.SkinsOf(monster))
            {
                if (skin == null || string.IsNullOrEmpty(skin.id)) continue;
                string id = GillaMonsterSkins.ItemOf(skin.id);
                if (!seen.Add(id)) continue;
                items.Add(new Item
                {
                    id = id, cls = "MonsterSkin", name = string.IsNullOrEmpty(skin.label) ? skin.id : skin.label, price = null,
                    monster = monster, rarity = skin.rarity.ToString(),
                    customData = "{\"monster\":\"" + monster + "\",\"rarity\":\"" + skin.rarity + "\"}",
                });
                nodes.Add(new KeyValuePair<string, int>(id, Mathf.Max(1, GillaMonsterSkins.WeightOf(skin))));
                skinCount++;
            }
            if (nodes.Count == 0) continue;
            string crate = GillaMonsterSkins.CrateOf(monster);
            string drops = GillaMonsterSkins.DropsOf(monster);
            if (!seen.Add(crate)) continue;
            tables.Add(new KeyValuePair<string, List<KeyValuePair<string, int>>>(drops, nodes));
            items.Add(new Item
            {
                id = crate, cls = "SkinCrate", name = monster.ToUpperInvariant() + " SKIN CRATE", price = GillaMonsterSkins.DefaultCratePrice,
                customData = "{\"monster\":\"" + monster + "\"}", table = drops, monster = monster,
            });
        }

        got = new Collected { items = items, version = version, coin = coin, bolt = bolt };
        if (!write)
        {
            summary = "";
            return null;
        }

        var sb = new StringBuilder();
        sb.Append("{\n  \"CatalogVersion\": ").Append(Q(version)).Append(",\n  \"Catalog\": [\n");
        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            sb.Append("    {\n");
            sb.Append("      \"ItemId\": ").Append(Q(it.id)).Append(",\n");
            sb.Append("      \"ItemClass\": ").Append(Q(it.cls)).Append(",\n");
            sb.Append("      \"CatalogVersion\": ").Append(Q(version)).Append(",\n");
            sb.Append("      \"DisplayName\": ").Append(Q(it.name)).Append(",\n");
            sb.Append("      \"Description\": null,\n");
            sb.Append("      \"VirtualCurrencyPrices\": ").Append(it.price.HasValue ? "{\n        " + Q(coin) + ": " + it.price.Value + "\n      }" : "{}").Append(",\n");
            sb.Append("      \"RealCurrencyPrices\": {},\n");
            sb.Append("      \"Tags\": [],\n");
            sb.Append("      \"CustomData\": ").Append(it.customData != null ? Q(it.customData) : "null").Append(",\n");
            sb.Append("      \"Consumable\": {\n        \"UsageCount\": ").Append(it.table != null ? "1" : "null").Append(",\n        \"UsagePeriod\": null,\n        \"UsagePeriodGroup\": null\n      },\n");
            if (it.table != null)
                sb.Append("      \"Container\": {\n        \"KeyItemId\": null,\n        \"ItemContents\": null,\n        \"ResultTableContents\": [\n          ").Append(Q(it.table)).Append("\n        ],\n        \"VirtualCurrencyContents\": null\n      },\n");
            else
                sb.Append("      \"Container\": null,\n");
            if (it.bundled != null)
            {
                sb.Append("      \"Bundle\": {\n        \"BundledItems\": [\n");
                for (int k = 0; k < it.bundled.Count; k++) sb.Append("          ").Append(Q(it.bundled[k])).Append(k + 1 < it.bundled.Count ? ",\n" : "\n");
                sb.Append("        ],\n        \"BundledResultTables\": [],\n        \"BundledVirtualCurrencies\": ");
                sb.Append(it.bundleCoins > 0 ? "{\n          " + Q(coin) + ": " + it.bundleCoins + "\n        }" : "null").Append("\n      },\n");
            }
            else sb.Append("      \"Bundle\": null,\n");
            sb.Append("      \"CanBecomeCharacter\": false,\n      \"IsStackable\": ").Append(it.table != null ? "true" : "false").Append(",\n      \"IsTradable\": false,\n      \"ItemImageUrl\": null,\n");
            sb.Append("      \"IsLimitedEdition\": false,\n      \"InitialLimitedEditionCount\": 0,\n      \"ActivatedMembership\": null\n");
            sb.Append(i + 1 < items.Count ? "    },\n" : "    }\n");
        }
        sb.Append("  ],\n  \"DropTables\": [");
        for (int t = 0; t < tables.Count; t++)
        {
            sb.Append(t == 0 ? "\n" : ",\n");
            sb.Append("    {\n      \"TableId\": ").Append(Q(tables[t].Key)).Append(",\n      \"Nodes\": [\n");
            List<KeyValuePair<string, int>> nodes = tables[t].Value;
            for (int k = 0; k < nodes.Count; k++)
            {
                sb.Append("        {\n          \"ResultItemType\": \"ItemId\",\n          \"ResultItem\": ").Append(Q(nodes[k].Key));
                sb.Append(",\n          \"Weight\": ").Append(nodes[k].Value).Append("\n        }").Append(k + 1 < nodes.Count ? ",\n" : "\n");
            }
            sb.Append("      ]\n    }");
        }
        sb.Append(tables.Count > 0 ? "\n  ]\n}\n" : "]\n}\n");

        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "PlayFab");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "GillaCatalog_" + version + ".json");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(dir, "README.md"), Readme(version, coin, bolt, path), new UTF8Encoding(false));
        summary = "cosmetics for sale " + sale + ", cosmetics only in bundles/retired " + unpriced + ", add-ons 4, name tags " + tagItems.Count +
                  ", bundles " + bundleItems.Count + ", monster skins " + skinCount + ", skin crates " + tables.Count + " (" + items.Count + " catalog items)";
        return path;
    }

    static string Q(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    static string Readme(string version, string coin, string bolt, string path)
    {
        return "<!--\n// ORIGINAL PROJECT ATTRIBUTION\n// Please preserve the original developer credits and attribution.\n" +
               "// This project contains substantial restoration, development,\n// optimization, and implementation work by the credited developer.\n" +
               "// Future modifications and contributions should retain existing\n// attribution and acknowledge the original work.\n-->\n" +
               "# PlayFab setup for the Gilla test project (legacy economy)\n\n" +
               "The game reads this switch: `Assets/Resources/GillaEconomySettings.asset` (Use PlayFab Economy on = everything is bought at\n" +
               "these PlayFab catalog prices with virtual currency; no Meta store / SKUs; nothing free). Title ID: `Assets/PlayFabSDK/Shared/Public/Resources/PlayFabSharedSettings.asset`.\n\n" +
               "1. **Economy (Legacy) > Currencies**: add\n" +
               "   - `" + coin + "` - display name **Coins**, initial deposit **" + StartingCoins + "** (the game's starting balance)\n" +
               "   - `" + bolt + "` - display name **Bolts**, initial deposit **0** (earned by mining/selling, spent in the bolt shop)\n" +
               "2. **Economy (Legacy) > Catalogs**: create catalog **" + version + "** and *Upload JSON* -> `" + Path.GetFileName(path) + "`.\n" +
               "   Set it as the primary catalog (optional; the game always names it).\n" +
               "3. **Title settings > API Features**: tick *Allow client to add virtual currency* (coins/bolts earned in play) and\n" +
               "   *Allow client to subtract virtual currency* (bolt shop). Purchases themselves use PurchaseItem, which checks the price.\n\n" +
               "Re-export after changing cosmetics or prices: Unity menu **Gilla > PlayFab > Export Legacy Catalog JSON**.\n\n" +
               "## Titles made after November 1, 2026: Economy v2\n\n" +
               "PlayFab doesn't let titles created after November 1, 2026 use the legacy economy (every legacy call answers \"This request is\n" +
               "not allowed due to API usage limits for the title\"). The game then switches to Economy v2 by itself (`GillaEconomySettings.asset`,\n" +
               "Economy: Auto; V2Only tries it on an older title). On such a title, instead of steps 1-3:\n\n" +
               "1. Unity menu **Gilla > PlayFab > Upload Economy v2 Catalog**: fill in the title ID and its secret key (Title settings > Secret Keys;\n" +
               "   used for the upload only, never saved), then **Upload**. It turns Economy v2 on and adds the currencies `" + coin + "` (Coins) and\n" +
               "   `" + bolt + "` (Bolts) and every item above, each with its item id as its Friendly ID. Monster skins cost their crate's price (Economy v2\n" +
               "   has no containers: the game rolls the crate and buys the skin), and each bundle also gives a marker item `<bundle>Bundle`.\n" +
               "   Run it again after changing cosmetics or prices.\n" +
               "2. Upload and deploy the newest `CloudScript/gilla_cloudscript.js`. Its `Economy` function gives each new account its " + StartingCoins + "\n" +
               "   starting coins and adds the coins and bolts earned in play (PlayFab doesn't let the game add to an inventory itself).\n" +
               "3. **Title settings > API Features**: untick *Disable player creation using Client/LoginWithCustomId*.\n\n" +
               "Give items or coins by hand under Players > the player > Inventory (V2), by Friendly ID (`PartyHat`, `" + coin + "`, a bundle like `Cowboy`).\n";
    }
}
