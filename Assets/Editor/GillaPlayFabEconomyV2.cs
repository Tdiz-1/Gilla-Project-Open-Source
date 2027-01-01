// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Editor-only (not part of the game). Puts the game's items in a PlayFab title's Economy v2 catalog, for titles made
// after Nov 1 2026, which can't use the legacy economy (GillaEconomy.V2.cs reads it). The items are the legacy
// catalog's (GillaPlayFabCatalogExport.Collect), each with its legacy item id as its Friendly ID:
//   - currencies: coins and bolts (Friendly IDs from GillaEconomySettings: CO, BO)
//   - every cosmetic, add-on, monster and name tag, at its coin price (unpriced ones only come in bundles / grants)
//   - every monster skin, at its crate's price: Economy v2 has no containers, so the game rolls the crate itself and
//     buys the skin it rolled (GillaMonsterSkins.BuyV2). The crates themselves aren't items here.
//   - every bundle, as an Economy v2 bundle of its items, its bonus coins and a marker item "<bundle>Bundle" (its
//     DisplayProperties.bundleOf names the bundle), so an account that bought it still owns the bundle by its name
// It turns Economy v2 on for the title if it's off, and updates items that are already there (by Friendly ID), so it
// can be run again after changing cosmetics or prices.
// Menu: Gilla > PlayFab > Upload Economy v2 Catalog. It asks for the title's secret key (Game Manager > Title
// settings > Secret Keys), which is used for this upload only: it isn't saved anywhere.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using PlayFab;
using UnityEditor;
using UnityEngine;

public class GillaPlayFabEconomyV2 : EditorWindow
{
    private const string ContentType = "gameitem";
    private const string StartDate = "2020-01-01T00:00:00Z";
    private const string MarkSuffix = "Bundle";

    [NonSerialized] private string secretKey = "";
    private string titleId = "";
    private Vector2 scroll;
    private volatile bool running;
    private readonly List<string> lines = new List<string>();

    [MenuItem("Gilla/PlayFab/Upload Economy v2 Catalog")]
    private static void Open()
    {
        var w = GetWindow<GillaPlayFabEconomyV2>(true, "Economy v2 Catalog", true);
        w.minSize = new Vector2(520, 360);
    }

    private void OnEnable()
    {
        if (string.IsNullOrEmpty(titleId) && PlayFabSettings.staticSettings != null) titleId = PlayFabSettings.staticSettings.TitleId ?? "";
    }

    private void OnInspectorUpdate()
    {
        if (running) Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Puts the game's coins, bolts, cosmetics, add-ons, monsters, skins and bundles in this PlayFab title's Economy v2 catalog " +
            "(for titles made after Nov 1 2026, which can't use the legacy economy). It turns Economy v2 on if it's off, and updates " +
            "items already there.\n\nThe secret key is in Game Manager > Title settings > Secret Keys. It's used for this upload only and isn't saved.",
            MessageType.Info);
        using (new EditorGUI.DisabledScope(running))
        {
            titleId = EditorGUILayout.TextField("Title ID", titleId).Trim();
            secretKey = EditorGUILayout.PasswordField("Secret key", secretKey).Trim();
            if (GUILayout.Button(running ? "Uploading..." : "Upload", GUILayout.Height(28)) && !running)
            {
                if (titleId.Length == 0 || secretKey.Length == 0)
                {
                    Say("Fill in the Title ID and the secret key first.");
                }
                else
                {
                    GillaPlayFabCatalogExport.Collected got = GillaPlayFabCatalogExport.Collect();
                    lock (lines) lines.Clear();
                    running = true;
                    string title = titleId, secret = secretKey;
                    Task.Run(async () =>
                    {
                        try
                        {
                            await Upload(title, secret, got);
                        }
                        catch (Exception e)
                        {
                            Say("STOPPED: " + e.Message);
                            Debug.LogWarning("[GillaPlayFab] Economy v2 upload stopped: " + e.Message);
                        }
                        finally
                        {
                            running = false;
                        }
                    });
                }
            }
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        string text;
        lock (lines) text = string.Join("\n", lines);
        EditorGUILayout.SelectableLabel(text, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true), GUILayout.MinHeight(180));
        EditorGUILayout.EndScrollView();
    }

    private void Say(string line)
    {
        lock (lines) lines.Add(line);
    }

    // ------------------------------------------------------------------ the upload

    private class Call
    {
        public HttpClient http;
        public string baseUrl, token;
        public Dictionary<string, object> creator;
    }

    private async Task Upload(string title, string secret, GillaPlayFabCatalogExport.Collected got)
    {
        using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) })
        {
            var c = new Call { http = http, baseUrl = "https://" + title + ".playfabapi.com" };
            Say("Signing in to title " + title + "...");
            IDictionary<string, object> signed = await Post(c, "/Authentication/GetEntityToken", new Dictionary<string, object>(), "X-SecretKey", secret);
            c.token = Text(signed, "EntityToken");
            var who = signed.TryGetValue("Entity", out object e) ? e as IDictionary<string, object> : null;
            c.creator = new Dictionary<string, object> { { "Id", who != null ? Text(who, "Id") : title }, { "Type", who != null ? Text(who, "Type") : "title" } };
            if (string.IsNullOrEmpty(c.token)) throw new Exception("PlayFab gave no entity token");

            await TurnOn(c);

            Dictionary<string, string> ids = await Published(c);
            Say("The catalog has " + ids.Count + " items already.");

            // 1. the currencies (prices name them by their catalog id)
            var currencies = new List<string> { got.coin, got.bolt };
            await Put(c, ids, got.coin, Item("currency", got.coin, "Coins", null));
            await Put(c, ids, got.bolt, Item("currency", got.bolt, "Bolts", null));
            await WaitFor(c, ids, currencies);
            string coinId = ids[got.coin];

            // 2. the items, and a marker for each bundle
            var cratePrice = new Dictionary<string, int>();
            foreach (var it in got.items)
            {
                if (it.table != null && it.monster != null && it.price.HasValue) cratePrice[it.monster] = it.price.Value;
            }
            var plain = new List<string>();
            var bundles = got.items.Where(it => it.bundled != null).ToList();
            foreach (var it in got.items)
            {
                if (it.bundled != null || it.table != null) continue;      // bundles next; crates aren't items in Economy v2
                int? price = it.price;
                if (it.cls == "MonsterSkin" && it.monster != null && cratePrice.TryGetValue(it.monster, out int crate)) price = crate;
                var props = new Dictionary<string, object> { { "class", it.cls } };
                if (it.monster != null) props["monster"] = it.monster;
                if (it.rarity != null) props["rarity"] = it.rarity;
                var body = Item("catalogItem", it.id, it.name, props);
                if (price.HasValue && price.Value > 0) body["PriceOptions"] = Price(coinId, price.Value);
                await Put(c, ids, it.id, body);
                plain.Add(it.id);
            }
            foreach (var b in bundles)
            {
                string mark = b.id + MarkSuffix;
                var props = new Dictionary<string, object> { { "class", "BundleMark" }, { "bundleOf", b.id } };
                await Put(c, ids, mark, Item("catalogItem", mark, b.name + " (OWNED)", props));
                plain.Add(mark);
            }
            Say("Waiting for PlayFab to publish " + plain.Count + " items...");
            await WaitFor(c, ids, plain);

            // 3. the bundles: their items, their bonus coins and their marker
            var done = new List<string>();
            foreach (var b in bundles)
            {
                var refs = new List<object>();
                var missing = new List<string>();
                foreach (string n in b.bundled)
                {
                    if (ids.TryGetValue(n, out string id)) refs.Add(new Dictionary<string, object> { { "Id", id }, { "Amount", 1 } });
                    else missing.Add(n);
                }
                if (b.bundleCoins > 0) refs.Add(new Dictionary<string, object> { { "Id", coinId }, { "Amount", b.bundleCoins } });
                refs.Add(new Dictionary<string, object> { { "Id", ids[b.id + MarkSuffix] }, { "Amount", 1 } });
                if (missing.Count > 0) Say("  " + b.id + ": not in the catalog, left out of the bundle: " + string.Join(", ", missing));
                var body = Item("bundle", b.id, b.name, new Dictionary<string, object> { { "class", "Bundle" } });
                body["ItemReferences"] = refs;
                if (b.price.HasValue && b.price.Value > 0) body["PriceOptions"] = Price(coinId, b.price.Value);
                await Put(c, ids, b.id, body);
                done.Add(b.id);
            }
            await WaitFor(c, ids, done);
            Say("DONE: " + (currencies.Count + plain.Count + done.Count) + " items in the Economy v2 catalog of title " + title + ".");
            Debug.Log("[GillaPlayFab] Economy v2 catalog uploaded to title " + title + ": " + (currencies.Count + plain.Count + done.Count) + " items");
        }
    }

    // Economy v2 on, with the content type the items use.
    private async Task TurnOn(Call c)
    {
        IDictionary<string, object> answer = await Post(c, "/Catalog/GetCatalogConfig", new Dictionary<string, object>());
        var config = answer.TryGetValue("Config", out object o) ? o as IDictionary<string, object> : null;
        if (config == null) config = new Dictionary<string, object>();
        bool change = false;
        if (!(config.TryGetValue("IsCatalogEnabled", out object on) && on is bool b && b))
        {
            config["IsCatalogEnabled"] = true;
            change = true;
        }
        var catalog = config.TryGetValue("Catalog", out object co) ? co as IDictionary<string, object> : null;
        if (catalog == null)
        {
            catalog = new Dictionary<string, object>();
            config["Catalog"] = catalog;
        }
        var types = catalog.TryGetValue("ContentTypes", out object ct) ? ct as IList<object> : null;
        if (types == null)
        {
            types = new List<object>();
            catalog["ContentTypes"] = types;
        }
        if (!types.Any(t => t != null && t.ToString() == ContentType))
        {
            types.Add(ContentType);
            change = true;
        }
        if (change)
        {
            await Post(c, "/Catalog/UpdateCatalogConfig", new Dictionary<string, object> { { "Config", config } });
            Say("Turned Economy v2 on for this title (content type \"" + ContentType + "\").");
        }
        else
        {
            Say("Economy v2 is on for this title.");
        }
    }

    // Friendly ID -> catalog id of every published item.
    private async Task<Dictionary<string, string>> Published(Call c)
    {
        var ids = new Dictionary<string, string>();
        string token = null;
        for (int page = 0; page < 60; page++)
        {
            var req = new Dictionary<string, object> { { "Count", 50 } };
            if (token != null) req["ContinuationToken"] = token;
            IDictionary<string, object> answer = await Post(c, "/Catalog/SearchItems", req);
            if (answer.TryGetValue("Items", out object list) && list is IList<object> items)
            {
                foreach (object o in items)
                {
                    var item = o as IDictionary<string, object>;
                    string friendly = Friendly(item);
                    if (friendly != null) ids[friendly] = Text(item, "Id");
                }
            }
            token = answer.TryGetValue("ContinuationToken", out object t) && t != null && t.ToString().Length > 0 ? t.ToString() : null;
            if (token == null) break;
        }
        return ids;
    }

    // Creates or updates (and publishes) one item; its catalog id goes in ids.
    private async Task Put(Call c, Dictionary<string, string> ids, string friendly, Dictionary<string, object> item)
    {
        item["CreatorEntity"] = c.creator;
        if (ids.TryGetValue(friendly, out string id))
        {
            item["Id"] = id;
            await Post(c, "/Catalog/UpdateDraftItem", new Dictionary<string, object> { { "Item", item }, { "Publish", true } });
            Say("  updated " + friendly);
            return;
        }
        try
        {
            IDictionary<string, object> made = await Post(c, "/Catalog/CreateDraftItem", new Dictionary<string, object> { { "Item", item }, { "Publish", true } });
            ids[friendly] = Text(made.TryGetValue("Item", out object m) ? m as IDictionary<string, object> : null, "Id");
            Say("  added " + friendly);
        }
        catch (Exception first)
        {
            // a draft with that Friendly ID, left from an earlier upload that didn't publish
            IDictionary<string, object> draft;
            try
            {
                var alt = new Dictionary<string, object> { { "Type", "FriendlyId" }, { "Value", friendly } };
                draft = await Post(c, "/Catalog/GetDraftItem", new Dictionary<string, object> { { "AlternateId", alt } });
            }
            catch (Exception)
            {
                throw new Exception(friendly + ": " + first.Message);
            }
            id = Text(draft.TryGetValue("Item", out object d) ? d as IDictionary<string, object> : null, "Id");
            if (string.IsNullOrEmpty(id)) throw new Exception(friendly + ": " + first.Message);
            item["Id"] = id;
            await Post(c, "/Catalog/UpdateDraftItem", new Dictionary<string, object> { { "Item", item }, { "Publish", true } });
            ids[friendly] = id;
            Say("  updated draft " + friendly);
        }
        if (string.IsNullOrEmpty(ids[friendly])) throw new Exception(friendly + ": PlayFab gave it no id");
    }

    // Publishing takes a moment: waits until all of them can be found (or says which didn't publish, and why).
    private async Task WaitFor(Call c, Dictionary<string, string> ids, List<string> wanted)
    {
        DateTime until = DateTime.UtcNow.AddMinutes(4);
        while (true)
        {
            Dictionary<string, string> now = await Published(c);
            var missing = wanted.Where(w => !now.ContainsKey(w)).ToList();
            if (missing.Count == 0) return;
            if (DateTime.UtcNow > until)
            {
                var why = new StringBuilder();
                foreach (string m in missing.Take(10))
                {
                    why.Append("\n  ").Append(m);
                    if (!ids.TryGetValue(m, out string id) || string.IsNullOrEmpty(id)) continue;
                    try
                    {
                        IDictionary<string, object> st = await Post(c, "/Catalog/GetPublishStatus", new Dictionary<string, object> { { "ItemId", id } });
                        why.Append(": ").Append(Text(st, "Status")).Append(" ").Append(Text(st, "StatusMessage"));
                    }
                    catch (Exception e)
                    {
                        why.Append(": ").Append(e.Message);
                    }
                }
                throw new Exception(missing.Count + " item(s) didn't publish (Game Manager > Economy > Catalog (V2) shows the drafts):" + why);
            }
            await Task.Delay(4000);
        }
    }

    // ------------------------------------------------------------------ items

    private Dictionary<string, object> Item(string type, string friendly, string name, Dictionary<string, object> props)
    {
        var item = new Dictionary<string, object>
        {
            { "Type", type },
            { "AlternateIds", new List<object> { new Dictionary<string, object> { { "Type", "FriendlyId" }, { "Value", friendly } } } },
            { "Title", new Dictionary<string, object> { { "NEUTRAL", string.IsNullOrEmpty(name) ? friendly : name } } },
            { "ContentType", ContentType },
            { "StartDate", StartDate },
        };
        if (props != null) item["DisplayProperties"] = props;
        return item;
    }

    private static Dictionary<string, object> Price(string currencyId, int amount)
    {
        var amounts = new List<object> { new Dictionary<string, object> { { "ItemId", currencyId }, { "Amount", amount } } };
        return new Dictionary<string, object> { { "Prices", new List<object> { new Dictionary<string, object> { { "Amounts", amounts } } } } };
    }

    private static string Friendly(IDictionary<string, object> item)
    {
        if (item == null || !item.TryGetValue("AlternateIds", out object a) || !(a is IList<object> alts)) return null;
        foreach (object o in alts)
        {
            var alt = o as IDictionary<string, object>;
            if (alt != null && Text(alt, "Type") == "FriendlyId") return Text(alt, "Value");
        }
        return null;
    }

    private static string Text(IDictionary<string, object> map, string key)
    {
        return map != null && map.TryGetValue(key, out object v) && v != null ? v.ToString() : null;
    }

    // ------------------------------------------------------------------ PlayFab's REST API

    private static ISerializerPlugin Json
    {
        get { return PluginManager.GetPlugin<ISerializerPlugin>(PluginContract.PlayFab_Serializer); }
    }

    // POSTs to the title's API (as the title, with its entity token unless another header is given) and answers the
    // reply's "data". Waits and asks again when PlayFab says to slow down.
    private async Task<IDictionary<string, object>> Post(Call c, string path, Dictionary<string, object> body, string header = null, string value = null)
    {
        string json = Json.SerializeObject(body);
        for (int attempt = 0; ; attempt++)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, c.baseUrl + path))
            {
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                request.Headers.Add(header ?? "X-EntityToken", header != null ? value : c.token);
                using (HttpResponseMessage response = await c.http.SendAsync(request))
                {
                    string text = await response.Content.ReadAsStringAsync();
                    var answer = (text.Length > 0 ? Json.DeserializeObject(text) : null) as IDictionary<string, object>;
                    if (response.IsSuccessStatusCode && answer != null)
                    {
                        return answer.TryGetValue("data", out object data) && data is IDictionary<string, object> d ? d : new Dictionary<string, object>();
                    }
                    string error = answer != null ? Text(answer, "error") : null;
                    double wait = 0;
                    if (answer != null && answer.TryGetValue("retryAfterSeconds", out object r) && r != null) double.TryParse(r.ToString(), out wait);
                    bool slowDown = (int)response.StatusCode == 429 || (error != null && (error.Contains("RateLimit") || error.Contains("Throttl") || error.Contains("Concurrent")));
                    if (slowDown && attempt < 10)
                    {
                        wait = Math.Max(wait, 2 + attempt * 2);
                        Say("  (PlayFab says slow down: waiting " + wait.ToString("0") + "s)");
                        await Task.Delay(TimeSpan.FromSeconds(wait));
                        continue;
                    }
                    string message = answer != null ? (Text(answer, "errorMessage") ?? error) : text;
                    string details = answer != null && answer.TryGetValue("errorDetails", out object det) && det != null ? " " + Json.SerializeObject(det) : "";
                    throw new Exception(path + ": " + (int)response.StatusCode + " " + message + details);
                }
            }
        }
    }
}
