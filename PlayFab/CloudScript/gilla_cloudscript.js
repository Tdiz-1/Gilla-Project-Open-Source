// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Gilla: PlayFab CloudScript (Legacy). Upload it under Game Manager > Automation > CloudScript (Legacy)
// > Revisions (see README.md next to it), and deploy that revision.
//
// handlers.reportPlayer  a player report from the game (GillaCloud.Reported) -> the moderators' Discord
// handlers.botReport     something odd the game saw (GillaBotReport)          -> the moderators' Discord
//
// handlers.Publish       what a player owns and which staff tags it may wear, for everyone to check (sign-in)
// handlers.Admin         the owner menu's admin pages (owners, devs): look up, give, ban, unban, menus
// handlers.ModAct        the staff menu (any staff): mute, kick, ban, kick from room, lift it all
// handlers.Economy       Economy v2 only: the starting coins, and coins/bolts earned or spent in play
// handlers.Poll          the poll board: the question (from POLL_URL), the YES / NO counts and your vote
// handlers.PollVote      the poll board: vote YES or NO, or switch your vote
//
// Both answer { ok: true } or { ok: false, refused: "...", wait: <ms> }. The game keeps working when
// these fail or aren't here: it logs it once and goes on.
//
// Open source: this script ships with NO real IDs or URLs. Put your own in the placeholders below (STAFF,
// DISCORD_WEBHOOK_URL, POLL_URL, CLOSED_LIST_ACCOUNT). There is no anti-cheat, no sign-in/auth check and no
// Meta store here: everything is bought with the title's coins (CO). The game's own functions (GetState, the
// queue's Earn/Buy/..., BuyAddon, SkinShop/BuySkin, friends, party, streaks...) are further down; see
// CLOUDSCRIPT_CHANGES.md next to this file for what each one takes and answers.

// >>>>> PASTE YOUR DISCORD WEBHOOK URL HERE (Discord: channel > Edit Channel > Integrations > Webhooks) <<<<<
var DISCORD_WEBHOOK_URL = "https://discord.com/api/webhooks/REPLACE_ME";
// Optional: a second webhook for the bot's reports (empty: the same one).
var DISCORD_BOT_WEBHOOK_URL = "";

// Rate limits, per reporting player (kept in their internal data, which only the server can see).
var REPORT_MIN_GAP_MS = 20 * 1000;          // between two reports
var REPORTS_PER_HOUR = 6;
var SAME_PLAYER_AGAIN_MS = 10 * 60 * 1000;  // the same reported player, from the same reporter
var BOT_REPORTS_PER_HOUR = 30;
var LIMITS_KEY = "Gilla.ReportLimits";

function now() {
    return new Date().getTime();
}

function clean(value, most) {
    var s = (value === undefined || value === null) ? "" : String(value);
    s = s.replace(/[\u0000-\u001f\u007f]/g, " ");
    s = s.replace(/@(everyone|here)/gi, "@$1");     // no mass pings
    s = s.replace(/`/g, "'");
    if (s.length > most) s = s.substring(0, most - 1) + "…";
    return s.trim();
}

function webhookSet(url) {
    return url && url.indexOf("REPLACE_ME") < 0 && url.indexOf("https://") === 0;
}

function readLimits() {
    try {
        var r = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [LIMITS_KEY] });
        if (r && r.Data && r.Data[LIMITS_KEY] && r.Data[LIMITS_KEY].Value) {
            return JSON.parse(r.Data[LIMITS_KEY].Value);
        }
    } catch (e) {
        log.error("reading report limits: " + e);
    }
    return { reports: [], bots: [], last: {} };
}

function saveLimits(limits) {
    var data = {};
    data[LIMITS_KEY] = JSON.stringify(limits);
    try {
        server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: data });
    } catch (e) {
        log.error("saving report limits: " + e);
    }
}

function recent(times, within) {
    var t = now();
    var kept = [];
    for (var i = 0; times && i < times.length; i++) {
        if (t - times[i] < within) kept.push(times[i]);
    }
    return kept;
}

function postToDiscord(url, payload) {
    try {
        var answer = http.request(url, "post", JSON.stringify(payload), "application/json");
        return { ok: true, answer: answer };
    } catch (e) {
        log.error("Discord webhook: " + e);
        return { ok: false, refused: "the webhook didn't take it" };
    }
}

handlers.reportPlayer = function (args, context) {
    args = args || {};
    if (!webhookSet(DISCORD_WEBHOOK_URL)) {
        log.info("reportPlayer: no webhook set (DISCORD_WEBHOOK_URL)");
        return { ok: false, refused: "reports aren't set up on this server" };
    }
    var reportedId = clean(args.reportedId, 32);
    if (!reportedId) return { ok: false, refused: "nobody to report" };
    if (reportedId === currentPlayerId) return { ok: false, refused: "that's you" };

    var limits = readLimits();
    var t = now();
    limits.reports = recent(limits.reports, 60 * 60 * 1000);
    limits.last = limits.last || {};
    var lastReport = limits.reports.length > 0 ? limits.reports[limits.reports.length - 1] : 0;
    if (t - lastReport < REPORT_MIN_GAP_MS) {
        return { ok: false, refused: "too fast", wait: REPORT_MIN_GAP_MS - (t - lastReport) };
    }
    if (limits.reports.length >= REPORTS_PER_HOUR) {
        return { ok: false, refused: "too many reports this hour", wait: 60 * 60 * 1000 - (t - limits.reports[0]) };
    }
    if (limits.last[reportedId] && t - limits.last[reportedId] < SAME_PLAYER_AGAIN_MS) {
        return { ok: true, refused: "reported them a moment ago" };
    }

    var reportedName = clean(args.reportedName, 40) || "?";
    var reason = clean(args.reason, 100) || "NO REASON GIVEN";
    var comment = clean(args.comment, 900);
    var room = clean(args.room, 60) || "?";
    var reporterName = clean(args.reporterName, 40) || "?";
    var voice = clean(args.voice, 300);   // what was heard of their voice (the game's voice recall), if anything
    var when = Number(args.time) > 0 ? new Date(Number(args.time)) : new Date(t);

    var payload = {
        username: "Gilla Reports",
        allowed_mentions: { parse: [] },
        embeds: [{
            title: "Player report: " + reason,
            color: 15158332,
            fields: [
                { name: "Reported", value: reportedName + "\n`" + reportedId + "`", inline: true },
                { name: "By", value: reporterName + "\n`" + currentPlayerId + "`", inline: true },
                { name: "Room", value: room, inline: true },
                { name: "Comment", value: comment || "-", inline: false },
                { name: "Voice", value: voice || "-", inline: false },
                { name: "Game version", value: clean(args.version, 30) || "?", inline: true }
            ],
            timestamp: when.toISOString()
        }]
    };
    var sent = postToDiscord(DISCORD_WEBHOOK_URL, payload);
    if (!sent.ok) return sent;
    limits.reports.push(t);
    limits.last[reportedId] = t;
    // forget old per-player marks
    for (var id in limits.last) {
        if (limits.last.hasOwnProperty(id) && t - limits.last[id] > SAME_PLAYER_AGAIN_MS) delete limits.last[id];
    }
    saveLimits(limits);
    return { ok: true };
};

handlers.botReport = function (args, context) {
    args = args || {};
    var url = webhookSet(DISCORD_BOT_WEBHOOK_URL) ? DISCORD_BOT_WEBHOOK_URL : DISCORD_WEBHOOK_URL;
    if (!webhookSet(url)) {
        return { ok: false, refused: "bot reports aren't set up on this server", wait: 60 * 60 * 1000 };
    }
    var limits = readLimits();
    var t = now();
    limits.bots = recent(limits.bots, 60 * 60 * 1000);
    if (limits.bots.length >= BOT_REPORTS_PER_HOUR) {
        return { ok: false, refused: "too many this hour", wait: 60 * 60 * 1000 - (t - limits.bots[0]) };
    }
    var payload = {
        username: "Gilla Bot",
        allowed_mentions: { parse: [] },
        embeds: [{
            title: clean(args.kind, 40) + ": " + clean(args.what, 180),
            color: 3447003,
            fields: [
                { name: "How", value: clean(args.how, 60) || "-", inline: true },
                { name: "Times", value: String(Number(args.count) || 1), inline: true },
                { name: "Room", value: clean(args.room, 60) || "?", inline: true },
                { name: "By", value: (clean(args.by, 40) || "?") + "\n`" + currentPlayerId + "`", inline: true },
                { name: "Where in the game", value: clean(args.caller, 120) || "-", inline: false },
                { name: "Build", value: clean(args.build, 20) + " / " + clean(args.version, 30), inline: true }
            ],
            timestamp: new Date(t).toISOString()
        }]
    };
    var sent = postToDiscord(url, payload);
    if (!sent.ok) return sent;
    limits.bots.push(t);
    saveLimits(limits);
    return { ok: true };
};


// ===================================================================================================
// Staff: who is what, by PlayFab ID (Game Manager > Players > pick the player > "PlayFab ID").
//   owner, dev         the OWNER / DEV tags and the owner menu (mods, and its admin pages: players, ban, grant)
//   admin, moderator   the ADMIN / MODERATOR tags and the staff menu (mute, kick, ban, kick from room)
// An owner may wear every staff tag. CONTENT CREATOR, BETA and VIP aren't here: they're items an account
// owns (CreatorTag, BetaTag, VipTag), like cosmetics.
// Anyone who isn't staff and uses a staff function is just refused ({ refused: "not staff" }); nobody is
// banned for it (no anti-cheat).
//
// >>>>> PUT YOUR STAFF HERE (your own PlayFab IDs, several per role: ["ID1", "ID2"]) <<<<<
// Left empty on purpose: this script is open source. With no owner listed, nobody has the owner menu.
var STAFF = {
    owner: [],
    dev: [],
    admin: [],
    moderator: []
};
// More without uploading a new revision: Game Manager > Content > Title Data > Internal Data, key
// "GillaStaff", value JSON like {"admin":["0123456789ABCDEF"],"moderator":["FEDCBA9876543210"]}
// (added to the lists above). Owners can also give and take the dev role in game: the owner menu's
// GRANT page, OWNER toggle.
var STAFF_KEY = "GillaStaff";
var ROLE_NAMES = ["owner", "dev", "admin", "moderator"];
// The items a role shows (what other players' games check a tag against: NameTitles.Items).
var ROLE_TAGS = {
    owner: ["OwnerTag", "DevTag", "Moderator", "ModMenu"],
    dev: ["DevTag"],
    admin: ["ModMenu"],
    moderator: ["Moderator"]
};
var CATALOG = "Cosmetics";
var COIN_CODE = "CO";
var BOLT_CODE = "BO";
var MENU_ITEMS = { op: "OPMenu", size: "SizeMenu", punch: "PunchMenu" };
var MOST_GIVEN = 1000000;
var ROOM_KICK_MINUTES = 30;

function isId(s) {
    return typeof s === "string" && /^[0-9A-Fa-f]{16}$/.test(s);
}

function upper(s) {
    return String(s).toUpperCase();
}

function listHas(list, id) {
    for (var i = 0; list && i < list.length; i++) {
        if (upper(list[i]) === upper(id)) return true;
    }
    return false;
}

function extraStaff() {
    try {
        var r = server.GetTitleInternalData({ Keys: [STAFF_KEY] });
        if (r && r.Data && r.Data[STAFF_KEY]) return JSON.parse(r.Data[STAFF_KEY]) || {};
    } catch (e) {
        log.error("reading " + STAFF_KEY + ": " + e);
    }
    return {};
}

// { owner, dev, admin, moderator, ownerMenu, staffMenu, any }
function rolesOf(id) {
    var extra = extraStaff();
    var r = { any: false };
    for (var i = 0; i < ROLE_NAMES.length; i++) {
        var role = ROLE_NAMES[i];
        r[role] = isId(id) && (listHas(STAFF[role], id) || listHas(extra[role], id));
        if (r[role]) r.any = true;
    }
    r.ownerMenu = r.owner || r.dev;
    r.staffMenu = r.any;
    return r;
}

function roleList(r) {
    var out = [];
    for (var i = 0; i < ROLE_NAMES.length; i++) if (r[ROLE_NAMES[i]]) out.push(ROLE_NAMES[i]);
    return out;
}

// A staff function asked for by someone who isn't staff: refused, nothing else (no ban, no report).
function notStaff(why) {
    log.info("not staff: " + currentPlayerId + " asked for " + clean(why, 60));
    return { refused: "not staff" };
}

function refuse(text) {
    var e = new Error(text);
    e.refused = text;
    return e;
}

function readOnly(target, data, isPublic, remove) {
    var req = { PlayFabId: target, Permission: isPublic ? "Public" : "Private" };
    if (data) req.Data = data;
    if (remove) req.KeysToRemove = remove;
    server.UpdateUserReadOnlyData(req);
}

// ===================================================================================================
// Economy v2. PlayFab doesn't let titles made after Nov 1 2026 use the legacy economy: server.GetUserInventory,
// GrantItemsToUser, AddUserVirtualCurrency... answer "not allowed due to API usage limits for the title". So the
// functions here read and change an account in the legacy economy first, and in Economy v2 when that fails. In
// Economy v2 the items are the same, each with its legacy item id as its Friendly ID, and coins and bolts are the
// currency items COIN_CODE / BOLT_CODE (PlayFab/README.md: Gilla > PlayFab > Upload Economy v2 Catalog in Unity).
var STARTING_COINS = 500;        // the legacy coins' initial deposit (Coins.Starting): Economy v2 gives it once
var MOST_EARNED = 100000;        // the most one Economy call adds or takes
var STARTED_KEY = "Gilla.Started";
var V2_PATHS = {
    GetInventoryItems: "/Inventory/GetInventoryItems",
    AddInventoryItems: "/Inventory/AddInventoryItems",
    SubtractInventoryItems: "/Inventory/SubtractInventoryItems",
    GetItems: "/Catalog/GetItems",
    SearchItems: "/Catalog/SearchItems"
};
var v2Token = null;

function said(e) {
    try { return JSON.stringify(e); } catch (x) { return String(e); }
}

// An Economy v2 call: through CloudScript's entity API when it has that call, else PlayFab's REST API with the
// title's entity token.
function v2(name, req) {
    if (typeof entity !== "undefined" && entity && typeof entity[name] === "function") return entity[name](req);
    if (!v2Token) {
        var t = entity.GetEntityToken({});
        v2Token = t && t.EntityToken;
        if (!v2Token) throw refuse("no entity token for Economy v2");
    }
    var raw = http.request("https://" + script.titleId + ".playfabapi.com" + V2_PATHS[name], "post", JSON.stringify(req),
        "application/json", { "X-EntityToken": v2Token });
    var answer = typeof raw === "string" ? JSON.parse(raw) : raw;
    if (!answer || answer.code !== 200) {
        throw refuse("Economy v2 " + name + ": " + ((answer && (answer.errorMessage || answer.error)) || "no answer"));
    }
    return answer.data || {};
}

// The account's title player entity (what Economy v2 keeps an inventory on).
function playerEntity(playFabId) {
    var info = server.GetUserAccountInfo({ PlayFabId: playFabId });
    var tp = info && info.UserInfo && info.UserInfo.TitleInfo && info.UserInfo.TitleInfo.TitlePlayerAccount;
    if (!tp || !tp.Id) throw refuse("that account has no title player account");
    return { Id: tp.Id, Type: tp.Type || "title_player_account" };
}

// A catalog item's name in the game: its Friendly ID, or the bundle a bundle's marker item stands for.
function v2NameOf(item) {
    var alt = (item && item.AlternateIds) || [];
    for (var i = 0; i < alt.length; i++) {
        if (alt[i].Type === "FriendlyId" && alt[i].Value) {
            var bundle = item.DisplayProperties && item.DisplayProperties.bundleOf;
            return bundle ? String(bundle) : alt[i].Value;
        }
    }
    return null;
}

function v2Names(ids) {
    var out = {};
    for (var i = 0; i < ids.length; i += 50) {
        var r = v2("GetItems", { Ids: ids.slice(i, i + 50) });
        var items = (r && r.Items) || [];
        for (var k = 0; k < items.length; k++) out[items[k].Id] = v2NameOf(items[k]);
    }
    return out;
}

// Every item name in the Economy v2 catalog (owners show it all), currencies left out.
function v2AllNames() {
    var names = [];
    var token = null;
    for (var page = 0; page < 40; page++) {
        var req = { Count: 50 };
        if (token) req.ContinuationToken = token;
        var r = v2("SearchItems", req);
        var items = (r && r.Items) || [];
        for (var i = 0; i < items.length; i++) {
            var n = v2NameOf(items[i]);
            if (n && items[i].Type !== "currency" && n !== COIN_CODE && n !== BOLT_CODE) names.push(n);
        }
        token = r && r.ContinuationToken;
        if (!token) break;
    }
    return names;
}

// server.GetUserInventory, or (the title refusing the legacy economy) the same answer made from Economy v2:
// { VirtualCurrency, Inventory: [{ ItemId, ItemInstanceId, CatalogVersion, v2Amount }], v2: true, entity }.
function inventoryOf(playFabId) {
    try {
        return server.GetUserInventory({ PlayFabId: playFabId });
    } catch (legacyError) {
        var ent, items = [];
        try {
            ent = playerEntity(playFabId);
            var token = null;
            for (var page = 0; page < 20; page++) {
                var req = { Entity: ent, Count: 50 };
                if (token) req.ContinuationToken = token;
                var r = v2("GetInventoryItems", req);
                items = items.concat((r && r.Items) || []);
                token = r && r.ContinuationToken;
                if (!token) break;
            }
        } catch (v2Error) {
            log.error("reading " + playFabId + ": legacy economy " + said(legacyError) + " | Economy v2 " + said(v2Error));
            throw legacyError;
        }
        var ids = [];
        for (var i = 0; i < items.length; i++) if (items[i].Id && ids.indexOf(items[i].Id) < 0) ids.push(items[i].Id);
        var names = v2Names(ids);
        var vc = {};
        var list = [];
        for (var k = 0; k < items.length; k++) {
            var name = names[items[k].Id];
            var amount = items[k].Amount || 0;
            if (!name || amount <= 0) continue;
            if (name === COIN_CODE || name === BOLT_CODE) {
                vc[name] = (vc[name] || 0) + amount;
                continue;
            }
            list.push({ ItemId: name, ItemInstanceId: "", CatalogVersion: CATALOG, v2Amount: amount });
        }
        return { VirtualCurrency: vc, Inventory: list, v2: true, entity: ent };
    }
}

// Adds (n > 0) or takes (n < 0) an Economy v2 item or currency, by its Friendly ID.
function v2Change(ent, name, n) {
    var req = { Entity: ent, Item: { AlternateId: { Type: "FriendlyId", Value: name } }, Amount: Math.abs(n) };
    if (n > 0) {
        v2("AddInventoryItems", req);
    } else if (n < 0) {
        req.DeleteEmptyStacks = true;
        v2("SubtractInventoryItems", req);
    }
}

// ---- Economy (Economy v2 only; the legacy economy does these itself): the starting coins, once per account, and
// coins/bolts earned or spent in play (GillaEconomy.V2.cs; legacy titles let the game do it: API Features).
handlers.Economy = function (args, context) {
    args = args || {};
    var action = String(args.action || "");
    try {
        var me = playerEntity(currentPlayerId);
        if (action === "start") {
            var flag = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [STARTED_KEY] });
            if (flag && flag.Data && flag.Data[STARTED_KEY]) return { given: 0 };
            v2Change(me, COIN_CODE, STARTING_COINS);
            var data = {};
            data[STARTED_KEY] = String(now());
            server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: data });
            return { given: STARTING_COINS };
        }
        var code = String(args.code || "");
        if (code !== COIN_CODE && code !== BOLT_CODE) return { refused: "no such currency" };
        var n = Math.floor(Number(args.amount) || 0);
        if (n <= 0) return { refused: "nothing to change" };
        if (n > MOST_EARNED) return { refused: "that is too much at once" };
        if (action === "earn") v2Change(me, code, n);
        else if (action === "spend") v2Change(me, code, -n);
        else return { refused: "unknown action" };
        return { ok: true };
    } catch (e) {
        log.error("Economy " + action + ": " + said(e));
        return { refused: (e && e.refused) || "the server couldn't do it in Economy v2" };
    }
};

// ---- Publish: what this account owns and which staff tags it may wear, written where only the server
// writes and every player can read (read-only data "Shown"). Other players' games show a cosmetic or a
// tag on this account only when it's there, so nothing can be forced on by a modded game. Owners and devs
// show the whole catalog (the game lets them wear everything).
handlers.Publish = function (args, context) {
    args = args || {};
    var r = rolesOf(currentPlayerId);
    // (args.ownerMenu / args.staffMenu, what the headset says it has switched on, are no longer checked: the
    // roles answered come from STAFF only, and nobody is banned for it.)
    var names = [];
    function add(n) { if (n && names.indexOf(n) < 0) names.push(n); }
    // staff tags come from the lists above only, never from items an account happens to hold
    var staffTags = [];
    for (var s in ROLE_TAGS) for (var st = 0; st < ROLE_TAGS[s].length; st++) staffTags.push(ROLE_TAGS[s][st]);
    var known = true;
    var inv = null;
    try {
        inv = inventoryOf(currentPlayerId);
    } catch (e) {
        inv = null;
    }
    var items = (inv && inv.Inventory) || [];
    if (!inv) {
        // Neither economy could be read here (Economy v2 needs CloudScript to reach it): what the game read from
        // Economy v2 itself (GillaEconomy.Owned). Staff tags still come only from the lists above.
        items = [];
        var told = typeof args.owned === "string" ? args.owned.split(",") : [];
        for (var o = 0; o < told.length && o < 1000; o++) {
            if (/^[A-Za-z0-9]{1,40}$/.test(told[o])) items.push({ ItemId: told[o] });
        }
        known = typeof args.owned === "string";
    }
    for (var i = 0; i < items.length; i++) {
        if (staffTags.indexOf(items[i].ItemId) >= 0) continue;
        if (!items[i].CatalogVersion || items[i].CatalogVersion === CATALOG) add(items[i].ItemId);
    }
    if (r.ownerMenu) {
        try {
            var cat = server.GetCatalogItems({ CatalogVersion: CATALOG });
            var all = (cat && cat.Catalog) || [];
            for (var c = 0; c < all.length; c++) add(all[c].ItemId);
        } catch (e) {
            try {
                var everything = v2AllNames();
                for (var v = 0; v < everything.length; v++) add(everything[v]);
            } catch (e2) {
                log.error("reading the catalog: legacy " + said(e) + " | Economy v2 " + said(e2));
            }
        }
    }
    var roles = roleList(r);
    for (var k = 0; k < roles.length; k++) {
        var tags = ROLE_TAGS[roles[k]] || [];
        for (var t = 0; t < tags.length; t++) add(tags[t]);
    }
    // (nothing known of what the account owns: what was published before stays)
    if (known) readOnly(currentPlayerId, { Shown: "v1:" + names.join(",") }, true);
    return { roles: roles, admin: r.ownerMenu, staff: r.staffMenu, root: r.owner };
};

// ---- Admin: the owner menu's admin pages (owners and devs).
function accountInfo(target, note) {
    var inv = inventoryOf(target);
    var vc = (inv && inv.VirtualCurrency) || {};
    var owned = [];
    var items = (inv && inv.Inventory) || [];
    for (var i = 0; i < items.length; i++) {
        if (owned.indexOf(items[i].ItemId) < 0) owned.push(items[i].ItemId);
    }
    if (rolesOf(target).ownerMenu) owned.push("ModMenu");
    var banned = false;
    try {
        var bans = server.GetUserBans({ PlayFabId: target });
        var list = (bans && bans.BanData) || [];
        for (var b = 0; b < list.length; b++) {
            var until = list[b].Expires ? new Date(list[b].Expires).getTime() : 0;
            if (list[b].Active && (!until || until > now())) banned = true;
        }
    } catch (e) {
        log.error("reading bans: " + e);
    }
    // XP is kept on each player's headset, so the server can't read it (0).
    var reply = { player: target, coins: vc[COIN_CODE] || 0, bolts: vc[BOLT_CODE] || 0, xp: 0, owned: owned, banned: banned };
    if (note) reply.refused = note;
    return reply;
}

function giveCurrency(target, code, amount) {
    var n = Math.floor(Number(amount) || 0);
    if (!n) return;
    if (Math.abs(n) > MOST_GIVEN) throw refuse("that is too much at once");
    try {
        if (n > 0) server.AddUserVirtualCurrency({ PlayFabId: target, VirtualCurrency: code, Amount: n });
        else server.SubtractUserVirtualCurrency({ PlayFabId: target, VirtualCurrency: code, Amount: -n });
    } catch (legacyError) {
        try {
            v2Change(playerEntity(target), code, n);
        } catch (v2Error) {
            log.error("giving " + n + " " + code + ": legacy economy " + said(legacyError) + " | Economy v2 " + said(v2Error));
            throw legacyError;
        }
    }
}

function setRole(target, role, on, me) {
    if (role === "owner") {
        // the in-game OWNER toggle: the dev role (the owner menu), given and taken by owners only
        if (!me.owner) throw refuse("only an owner can change the owner menu");
        if (listHas(STAFF.owner, target) || listHas(STAFF.dev, target)) throw refuse("that one is set in the CloudScript");
        var extra = extraStaff();
        var devs = extra.dev || [];
        var kept = [];
        for (var i = 0; i < devs.length; i++) if (isId(devs[i]) && upper(devs[i]) !== upper(target)) kept.push(upper(devs[i]));
        if (on) kept.push(upper(target));
        extra.dev = kept;
        server.SetTitleInternalData({ Key: STAFF_KEY, Value: JSON.stringify(extra) });
        return;
    }
    var item = MENU_ITEMS[role];
    if (!item) throw refuse("no such menu");
    var inv = inventoryOf(target);
    var have = [];
    var amount = 0;
    var items = (inv && inv.Inventory) || [];
    for (var k = 0; k < items.length; k++) {
        if (items[k].ItemId === item) {
            have.push({ PlayFabId: target, ItemInstanceId: items[k].ItemInstanceId });
            amount += items[k].v2Amount || 1;
        }
    }
    if (inv && inv.v2) {
        if (on && have.length === 0) v2Change(inv.entity, item, 1);
        if (!on && amount > 0) v2Change(inv.entity, item, -amount);
        return;
    }
    if (on && have.length === 0) server.GrantItemsToUser({ PlayFabId: target, CatalogVersion: CATALOG, ItemIds: [item] });
    if (!on && have.length > 0) server.RevokeInventoryItems({ Items: have });
}

handlers.Admin = function (args, context) {
    args = args || {};
    var action = String(args.action || "");
    var me = rolesOf(currentPlayerId);
    if (!me.ownerMenu) return notStaff("admin " + (action || "call"));
    if (action === "check") return { admin: true, root: me.owner };
    var target = upper(args.target || "");
    if (!isId(target)) return { refused: "no such account" };
    try {
        if (action === "give") {
            giveCurrency(target, COIN_CODE, args.coins);
            giveCurrency(target, BOLT_CODE, args.bolts);
            if (args.xp) return accountInfo(target, "xp is saved on the player's headset, not here");
        } else if (action === "ban") {
            if (rolesOf(target).owner) return { refused: "an owner can't be banned" };
            var hours = Math.floor(Number(args.hours) || 0);
            var ban = { PlayFabId: target, Reason: clean(args.reason || "Banned by staff", 120) };
            if (hours > 0) ban.DurationInHours = hours;
            server.BanUsers({ Bans: [ban] });
        } else if (action === "unban") {
            server.RevokeAllBansForUser({ PlayFabId: target });
        } else if (action === "role") {
            setRole(target, String(args.role || ""), args.on === true, me);
        } else if (action !== "info") {
            return { refused: "unknown action" };
        }
        return accountInfo(target);
    } catch (e) {
        if (e && e.refused) return { refused: e.refused };
        log.error("admin " + action + " on " + target + ": " + JSON.stringify(e));
        return { refused: "the server couldn't do that" };
    }
};

// ---- ModAct: the staff menu (any staff role). What's written is read by the game: the target's own
// MuteUntil / MuteWhy / KickUntil / KickWhy / RoomKick ("room|until|why"), and everyone's Muted / Banned.
function rank(r) {
    return r.owner ? 4 : r.dev ? 3 : r.admin ? 2 : r.moderator ? 1 : 0;
}

handlers.ModAct = function (args, context) {
    args = args || {};
    var action = String(args.action || "");
    var me = rolesOf(currentPlayerId);
    if (!me.staffMenu) return notStaff("staff " + (action || "call"));
    var target = upper(args.player || "");
    if (!isId(target)) return { refused: "no such account" };
    if (upper(target) === upper(currentPlayerId)) return { refused: "not on yourself" };
    if (rank(rolesOf(target)) >= rank(me)) return { refused: "they're staff too" };
    var minutes = Math.floor(Number(args.minutes) || 0);
    var reason = clean(args.reason || "", 120);
    var t = now();
    var until = minutes > 0 ? t + minutes * 60 * 1000 : -1;   // -1: for good
    var untilText = until < 0 ? "forever" : String(until);
    try {
        if (action === "mute") {
            readOnly(target, { MuteUntil: untilText, MuteWhy: reason }, false);
            readOnly(target, { Muted: untilText }, true);
        } else if (action === "kick") {
            readOnly(target, { KickUntil: untilText, KickWhy: reason }, false);
        } else if (action === "ban") {
            var ban = { PlayFabId: target, Reason: reason || "Banned by staff" };
            if (minutes > 0) ban.DurationInHours = Math.max(1, Math.ceil(minutes / 60));
            server.BanUsers({ Bans: [ban] });
            readOnly(target, { Banned: untilText }, true);
        } else if (action === "roomkick") {
            var room = clean(args.room || "", 60);
            if (!room) return { refused: "no room" };
            until = t + ROOM_KICK_MINUTES * 60 * 1000;
            readOnly(target, { RoomKick: room + "|" + until + "|" + reason }, false);
        } else if (action === "clear") {
            server.RevokeAllBansForUser({ PlayFabId: target });
            readOnly(target, null, false, ["MuteUntil", "MuteWhy", "KickUntil", "KickWhy", "RoomKick"]);
            readOnly(target, null, true, ["Muted", "Banned"]);
            until = 0;
        } else {
            return { refused: "unknown action" };
        }
    } catch (e) {
        log.error("staff " + action + " on " + target + ": " + JSON.stringify(e));
        return { refused: "the server couldn't do that" };
    }
    var name = "";
    try {
        var p = server.GetPlayerProfile({ PlayFabId: target });
        name = (p && p.PlayerProfile && p.PlayerProfile.DisplayName) || "";
    } catch (e) { }
    return { did: action, name: name, until: until < 0 ? 0 : until };
};

// ---- SkinDupe: a monster skin that came out of a skin crate (GillaMonsterSkins) when the account had it
// already. The extra copy is taken back and coins are given for it, by the skin's rarity (its catalog
// item's CustomData {"monster":..,"rarity":..}). Answers { bought: <skin>, coins: <CO balance> } or
// { refused: "...", coins }. Uses CATALOG and COIN_CODE from the top of gilla_cloudscript.js.
// Optional: without it the game keeps the duplicate and says DUPLICATE.
var SKIN_CLASS = "MonsterSkin";
var SKIN_DUPE_REFUND = { Common: 100, Rare: 200, Epic: 400, Legendary: 800 };   // GillaMonsterSkins.DupeRefunds

handlers.SkinDupe = function (args, context) {
    args = args || {};
    var id = String(args.skin || "");
    var inv = server.GetUserInventory({ PlayFabId: currentPlayerId });
    var coins = (inv && inv.VirtualCurrency && inv.VirtualCurrency[COIN_CODE]) || 0;
    var items = (inv && inv.Inventory) || [];
    var copies = [];
    for (var i = 0; i < items.length; i++) {
        var it = items[i];
        if (it.ItemId === id && it.ItemClass === SKIN_CLASS && (!it.CatalogVersion || it.CatalogVersion === CATALOG)) copies.push(it);
    }
    if (copies.length < 2) return { refused: "no extra copy of that skin", coins: coins };
    var rarity = "";
    try {
        var cat = server.GetCatalogItems({ CatalogVersion: CATALOG });
        var all = (cat && cat.Catalog) || [];
        for (var c = 0; c < all.length; c++) {
            if (all[c].ItemId === id) {
                rarity = (JSON.parse(all[c].CustomData || "{}") || {}).rarity || "";
                break;
            }
        }
    } catch (e) {
        log.error("reading " + id + "'s rarity: " + e);
    }
    var refund = SKIN_DUPE_REFUND[rarity] || 0;
    // the copy goes first: a second call for the same copy fails here and gives nothing
    server.RevokeInventoryItem({ PlayFabId: currentPlayerId, ItemInstanceId: copies[copies.length - 1].ItemInstanceId });
    if (refund > 0) {
        var r = server.AddUserVirtualCurrency({ PlayFabId: currentPlayerId, VirtualCurrency: COIN_CODE, Amount: refund });
        coins = (r && typeof r.Balance === "number") ? r.Balance : coins + refund;
    }
    return { bought: id, coins: coins };
};

// ===================================================================================================
// The poll board (GillaPoll). The question is whatever POLL_URL says: edit that paste to ask something new
// (an empty paste: no poll). Every player has one vote, YES or NO, and can switch it; a new question starts
// the count afresh. The votes are kept in Title Internal Data, split 16 ways by the last letter of the
// voter's PlayFab id ("Gilla.PollVotes.0" .. "Gilla.PollVotes.F"), each { poll, votes: { <id>: "y" | "n" } }.
// The voter's own vote is also kept in their internal data, so one lost to two votes landing at once is
// put back the next time they look.
// Both answer { poll, question, yes, no, mine, ends: 0 (no end), next: 0, now, changed } or { refused }.
// >>>>> YOUR POLL QUESTION'S URL: a page that answers the question as plain text (e.g. a pastebin "raw" link).
// Empty: no poll (the board says there's none). <<<<<
var POLL_URL = "";
var POLL_READ_EVERY_MS = 60 * 1000;   // the paste is read at most this often; the last copy is kept
var POLL_VOTE_GAP_MS = 2000;          // between two votes from one player
var POLL_QUESTION_KEY = "Gilla.PollQuestion";
var POLL_VOTES_KEY = "Gilla.PollVotes.";
var POLL_MINE_KEY = "Gilla.PollVote";
var POLL_SHARDS = "0123456789ABCDEF";
var POLL_MOST = 200;                  // the question's most characters

function pollParse(s, fallback) {
    try {
        return s ? (JSON.parse(s) || fallback) : fallback;
    } catch (e) {
        return fallback;
    }
}

// A question's poll number: the same text is the same poll.
function pollId(question) {
    var h = 5381;
    for (var i = 0; i < question.length; i++) h = ((h * 33) ^ question.charCodeAt(i)) | 0;
    h = h & 0x7fffffff;
    return h === 0 ? 1 : h;
}

function pollShardKey(id) {
    var c = upper(String(id || "")).slice(-1);
    return POLL_VOTES_KEY + (c !== "" && POLL_SHARDS.indexOf(c) >= 0 ? c : "0");
}

function pollRead() {
    var keys = [POLL_QUESTION_KEY];
    for (var i = 0; i < POLL_SHARDS.length; i++) keys.push(POLL_VOTES_KEY + POLL_SHARDS.charAt(i));
    var r = server.GetTitleInternalData({ Keys: keys });
    return (r && r.Data) || {};
}

// The question now: the kept copy, or POLL_URL read again when that copy is old.
function pollQuestion(data) {
    var kept = pollParse(data[POLL_QUESTION_KEY], {});
    var q = typeof kept.q === "string" ? kept.q : "";
    if (!POLL_URL) return "";   // no poll set up
    if (now() - (kept.at || 0) < POLL_READ_EVERY_MS) return q;
    try {
        var raw = String(http.request(POLL_URL, "get", "", "text/plain", { "User-Agent": "GillaPoll/1.0" }) || "");
        if (/<html|<!doctype/i.test(raw)) throw new Error("got a web page, not the paste");
        q = clean(raw.replace(/\s+/g, " "), POLL_MOST);
    } catch (e) {
        log.error("reading the poll question from " + POLL_URL + ": " + e);   // keeps the last copy
    }
    try {
        server.SetTitleInternalData({ Key: POLL_QUESTION_KEY, Value: JSON.stringify({ q: q, at: now() }) });
    } catch (e) {
        log.error("keeping the poll question: " + e);
    }
    return q;
}

// This player's vote on this poll, as the vote lists have it: "yes", "no" or "".
function pollTheirs(data, poll) {
    var shard = pollParse(data[pollShardKey(currentPlayerId)], null);
    if (!shard || shard.poll !== poll || !shard.votes) return "";
    var c = shard.votes[upper(currentPlayerId)];
    return c === "y" ? "yes" : (c === "n" ? "no" : "");
}

// Puts this player's vote in their list (and in data, to count it).
function pollPut(data, poll, choice) {
    var key = pollShardKey(currentPlayerId);
    var shard = pollParse(data[key], null);
    if (!shard || shard.poll !== poll || !shard.votes) shard = { poll: poll, votes: {} };
    shard.votes[upper(currentPlayerId)] = choice === "yes" ? "y" : "n";
    data[key] = JSON.stringify(shard);
    server.SetTitleInternalData({ Key: key, Value: data[key] });
}

function pollMine() {
    try {
        var r = server.GetUserInternalData({ PlayFabId: currentPlayerId, Keys: [POLL_MINE_KEY] });
        if (r && r.Data && r.Data[POLL_MINE_KEY]) return pollParse(r.Data[POLL_MINE_KEY].Value, {});
    } catch (e) {
        log.error("reading " + currentPlayerId + "'s poll vote: " + e);
    }
    return {};
}

function pollAnswer(data, question, mine, changed) {
    var poll = question ? pollId(question) : 0;
    var yes = 0, no = 0;
    for (var i = 0; poll && i < POLL_SHARDS.length; i++) {
        var shard = pollParse(data[POLL_VOTES_KEY + POLL_SHARDS.charAt(i)], null);
        if (!shard || shard.poll !== poll || !shard.votes) continue;
        for (var id in shard.votes) {
            if (!shard.votes.hasOwnProperty(id)) continue;
            if (shard.votes[id] === "y") yes++;
            else if (shard.votes[id] === "n") no++;
        }
    }
    return { poll: poll, question: question, yes: yes, no: no, mine: mine || "", ends: 0, next: 0, now: now(), changed: !!changed };
}

handlers.Poll = function (args, context) {
    var data = pollRead();
    var question = pollQuestion(data);
    var poll = question ? pollId(question) : 0;
    var mine = poll ? pollTheirs(data, poll) : "";
    if (poll && !mine) {
        var own = pollMine();
        if (own.poll === poll && (own.choice === "yes" || own.choice === "no")) {
            try {
                pollPut(data, poll, own.choice);   // lost to two votes at once: put it back
                mine = own.choice;
            } catch (e) {
                log.error("putting back " + currentPlayerId + "'s poll vote: " + e);
            }
        }
    }
    return pollAnswer(data, question, mine, false);
};

// args: { poll, choice: "yes" | "no" }. Voting the other way switches the vote.
handlers.PollVote = function (args, context) {
    args = args || {};
    var choice = String(args.choice || "");
    if (choice !== "yes" && choice !== "no") return { refused: "VOTE YES OR NO" };
    var own = pollMine();
    if (own.at && now() - own.at < POLL_VOTE_GAP_MS) return { refused: "WAIT A MOMENT" };
    var data = pollRead();
    var question = pollQuestion(data);
    var poll = question ? pollId(question) : 0;
    if (!poll) return { refused: "NO POLL RIGHT NOW" };
    if (Number(args.poll) !== poll) return pollAnswer(data, question, pollTheirs(data, poll), true);
    if (pollTheirs(data, poll) !== choice) pollPut(data, poll, choice);
    var mine = {};
    mine[POLL_MINE_KEY] = JSON.stringify({ poll: poll, choice: choice, at: now() });
    try {
        server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: mine });
    } catch (e) {
        log.error("keeping " + currentPlayerId + "'s poll vote: " + e);
    }
    return pollAnswer(data, question, choice, false);
};


// ===================================================================================================
// ===================================================================================================
// THE GAME'S OWN FUNCTIONS (added for the rebuilt game: GillaCloud and friends call these by name).
// Everything below is plain ES5. Every price is in the title's coins (CO); nothing is sold for real money.
// What each function takes and answers: CLOUDSCRIPT_CHANGES.md next to this file.
// ===================================================================================================

// ---------------------------------------------------------------------------------------------------
// >>>>> TABLES THE OWNER MAY EDIT <<<<<
// ---------------------------------------------------------------------------------------------------

// Coin prices for what the catalog has no CO price for (or isn't in the catalog at all). A catalog price
// always wins over this table. The key is the game's sku or item name.
var COIN_PRICES = {
    // monsters the catalog doesn't have yet (MonsterChoice.Coins in the game is 2,500)
    gilla_monster_auger: 2500,
    gilla_monster_grapple: 2500,
    gilla_monster_brute: 2500,
    // bundles the catalog doesn't have (the game's CoinPrice: 1,000 coins per dollar of the old store price)
    gilla_bundle_bandage: 3000,
    gilla_bundle_construction: 4000,
    gilla_bundle_evilsanta: 3000,
    gilla_bundle_og: 5000,
    // PvP blasts (GillaPvpBlasts)
    gilla_blast_electric: 1500,
    gilla_blast_ice: 1500,
    gilla_blast_hole: 1500,
    gilla_blast_nuke: 2000,
    gilla_blast_banana: 1500,
    gilla_blast_slime: 1500,
    gilla_blast_fireworks: 1500,
    gilla_blast_bats: 1500,
    gilla_blast_glitch: 2000,
    gilla_blast_tornado: 2000,
    // win-streak buy-backs (GillaWinStreak.BackSkus: the price goes up every 3 buy-backs)
    gilla_streak_back_1: 1000,
    gilla_streak_back_2: 2000,
    gilla_streak_back_3: 3000
};

// >>>>> MONSTER SKIN PRICES, in coins, by rarity (the day's skin in the skin shop: SkinShop / BuySkin). <<<<<
// >>>>> CHANGE THESE to set what a skin costs. <<<<<
var SKIN_PRICES = { Common: 500, Rare: 1000, Epic: 2000, Legendary: 4000 };
// The base chance of each rarity being the day's skin, in percent (the shop shows these as the "rates").
var SKIN_RATES = { Common: 60, Rare: 26, Epic: 10, Legendary: 4 };

// Bolt-shop prices, in bolts (GillaBoltShop.Catalog / Retired: must match the game).
var BOLT_PRICES = {
    Egg: 5, BearTrap: 35, Dynamite: 50, WoodPickaxe: 100, MetalPickaxe: 400, Backpack: 150,
    ObsidianPickaxe: 800, EmberPickaxe: 5000, TacticalBackpack: 500, Tablet: 60
};

var DAILY_COINS = 100;            // given once per UTC day (GetState); a bundle with dailyCoins gives more
var QUEST_COINS = 50;             // per daily quest claimed (GillaQuests.CoinsEach)
var BUNDLE_GIVES_COINS = false;   // true: a coin-bought bundle also gives the coins it came with in the store days
var EARN_MOST_PER_CALL = 0;       // bolts one Earn may add (0: no limit); over it the rest is "pace-limit"
var EARN_MOST_PER_DAY = 0;        // bolts Earn may add per UTC day (0: no limit); over it: "day-limit"
var XP_MOST_PER_BUY = 10000;      // the game sends XP buys in parts of at most this
var STREAK_BUYABLE_FROM = 3;      // a lost streak this long or longer can be bought back...
var STREAK_BACK_MS = 12 * 60 * 60 * 1000;   // ...for this long after it was lost
var STREAK_STAT = "WinStreak";    // the player statistic the streak board (StreakTop) reads
var STREAK_TOP_FROM = 3;          // the board lists streaks this long or longer
var FRIENDS_MOST = 100;           // friends (and requests) per player
var FRIENDS_PAGE = 8;             // friends whose where-they-are is read per FriendsState
var FRIEND_ACTIONS_PER_HOUR = 120;
var PRESENCE_STALE_MS = 4 * 60 * 1000;      // a "Presence" older than this: offline
var PARTY_MOST = 5;               // the leader included (the game says "THE PARTY'S FULL (5)")
var PARTY_INVITE_MS = 10 * 60 * 1000;       // a party invite lasts this long
var LOBBY_KICK_MINUTES = 720;     // ModAction "lobbykick": kept out of that one lobby this long
var CLOSED_CODES_MOST = 50;       // ModAction "closecode": room codes closed at once
var MOD_ACTIONS_PER_HOUR = 60;    // per staff member
var ONLINE_REPORT_GAP_MS = 60 * 1000;

// >>>>> The account whose read-only data lists closed room codes. It must be the same PlayFab ID as
// GillaModeration.ClosedListAccount in the game's C#. Empty: "closecode" isn't available. <<<<<
var CLOSED_LIST_ACCOUNT = "";

// The game's skus, mapped to catalog items. Bundles: the game's CosmeticCatalog sku -> the catalog's bundle
// item (its contents are what's given); "items" for the bundles the catalog doesn't have.
var SKU_ITEMS = {
    gilla_size_menu: "SizeMenu",
    gilla_op_menu: "OPMenu",
    gilla_punch_menu: "PunchMenu",
    gilla_teleport_menu: "TeleportMenu",
    gilla_monster_robot: "MonsterRobot",
    gilla_monster_rot: "MonsterRot",
    gilla_monster_crush: "MonsterCrush",
    gilla_monster_pickaxe: "MonsterPickaxe",
    gilla_monster_skewer: "MonsterSkewer",
    gilla_monster_auger: "MonsterAuger",
    gilla_monster_grapple: "MonsterGrapple",
    gilla_monster_brute: "MonsterBrute",
    gilla_blast_electric: "BlastElectric",
    gilla_blast_ice: "BlastIce",
    gilla_blast_hole: "BlastHole",
    gilla_blast_nuke: "BlastNuke",
    gilla_blast_banana: "BlastBanana",
    gilla_blast_slime: "BlastSlime",
    gilla_blast_fireworks: "BlastFireworks",
    gilla_blast_bats: "BlastBats",
    gilla_blast_glitch: "BlastGlitch",
    gilla_blast_tornado: "BlastTornado"
};
// name: the game's bundle name (Coins' "U:" op, BuyBundle); bundle: the catalog's bundle item; tag: the name tag
// that comes with it; daily: its daily coins in place of DAILY_COINS; xpBoost: XP x1.5 for good.
var BUNDLES = {
    gilla_bundle_cowboy: { name: "Cowboy", bundle: "Cowboy" },
    gilla_bundle_vip: { name: "VIP", bundle: "VIP", tag: "VipTag", daily: 150, xpBoost: true },
    gilla_bundle_boss: { name: "Boss", bundle: "Boss" },
    gilla_bundle_nerd: { name: "Nerd", bundle: "Nerd" },
    gilla_bundle_santa: { name: "Santa", bundle: "Santa" },
    gilla_bundle_snowman: { name: "Snowman", bundle: "Snowman" },
    gilla_bundle_elf: { name: "Elf", bundle: "Elf" },
    gilla_bundle_og: { name: "OG", bundle: "OGPack" },
    gilla_bundle_bandage: { name: "Bandage", bundle: "Bandage" },
    gilla_bundle_construction: { name: "Construction", bundle: "Construction" },
    gilla_bundle_evilsanta: { name: "EvilSanta", bundle: "EvilSanta" }
};
var STREAK_BACK_SKUS = ["gilla_streak_back_1", "gilla_streak_back_2", "gilla_streak_back_3"];
var COIN_PACK_SKUS = ["gilla_coins_1500", "gilla_coins_3500", "gilla_coins_8000", "gilla_coins_18000"];
var SKIN_SKUS = { common: "gilla_skin_common", rare: "gilla_skin_rare", epic: "gilla_skin_epic", legendary: "gilla_skin_legendary" };
var SKIN_RARITIES = ["Common", "Rare", "Epic", "Legendary"];

// The daily quests (GillaQuests.Pool, in order): XP each. Index 7 (Stow) is retired.
var QUEST_XP = [200, 150, 300, 200, 125, 125, 150, 125, 175, 200, 100, 100];
var QUEST_RETIRED = [7];
var QUEST_RECYCLE_STATS = 4;      // pool indices below this are recycler quests (one a day at most)

// The advent calendar's doors 11..25 (GillaAdvent.Gifts): [kind, amount]; kinds coins / xp / bolts / item.
var ADVENT_YEAR = 2026;
var ADVENT_GIFTS = [
    ["xp", 750], ["bolts", 1500], ["coins", 200], ["xp", 1000], ["bolts", 2000], ["coins", 200], ["xp", 1000],
    ["bolts", 2000], ["coins", 250], ["xp", 1500], ["bolts", 2500], ["coins", 250], ["xp", 1500], ["coins", 500],
    ["item", "TinySnowman"]
];

// The catalog as exported (title-1C9B1A-Cosmetics.json): used when the legacy catalog can't be read (an
// Economy v2 title). Prices in CO (0: not sold on its own).
var FALLBACK_PRICES = {"PropellerCap":750,"PartyHat":500,"TopHat":750,"Crown":1000,"CowboyHat":750,"BaseballCap":500,"VikingHelmet":750,"ChefHat":500,"Beanie":500,"Shades":500,"BunnyEars":750,"WizardHat":1000,"BowTie":500,"Necktie":500,"GoldChain":1000,"Scarf":750,"Bandana":500,"Backpack":750,"AngelWings":1000,"BatWings":1000,"Cape":1000,"Jetpack":1000,"TurtleShell":750,"BoxingGloves":1000,"FoamFinger":750,"SpikedBracelet":750,"Sweatband":500,"GoldBangles":750,"TinyPupils":500,"BigPupils":500,"BlueEyes":500,"GreenEyes":500,"GoldEyes":750,"RedEyes":750,"BigBlueEyes":750,"PugEyes":750,"ReaperSkin":0,"ReaperHood":0,"SoulScythe":0,"VoidWalkerSkin":0,"OrbitCrown":0,"BlackHole":0,"DragonSkin":0,"DragonHorns":0,"DragonWings":0,"DragonTail":0,"OGBadge":0,"OGGlasses":0,"OGPuppets":1000,"VIPSuit":1000,"VIPFedora":1000,"VIPTie":0,"VIPCuffs":750,"OGMonkey":0,"CoconutHat":750,"Pacifier":500,"Diaper":0,"VIPEyes":750,"HardHat":750,"DerpEyes":500,"SamuraiHat":0,"BucketHat":500,"WatermelonHat":750,"SkiMask":1000,"IcedShades":1000,"IcedChain":1000,"Plunger":500,"BuckTeeth":500,"ClownNose":0,"DuckFloat":0,"CatEars":750,"DogEars":750,"OutlawHat":1000,"Moustache":1000,"OutlawVest":1000,"Revolver":1000,"Toothpick":250,"Tongue":500,"ChubbyFace":500,"NerdGlasses":1000,"Pencil":1000,"Apple":1000,"TrafficCone":500,"SantaJacket":1000,"SantaCap":1000,"SantaFullBeard":1000,"SnowTopHat":1000,"CarrotNose":1000,"SnowmanSuit":1000,"ElfHat":1000,"ElfEars":1000,"ElfTunic":1000,"ElfCandyCane":1000,"ReindeerAntlers":1000,"RudolphNose":750,"PenguinHat":1000,"SnowGlobeHead":1000,"TreeHat":1000,"GiftBoxHat":1000,"GingerbreadHouseHat":1000,"IceBlockHead":1000,"TangledLights":1000,"LightUpSweater":1000,"GingerbreadMan":750,"SizeMenu":2500,"PunchMenu":2500,"OPMenu":5000,"TeleportMenu":2500,"MonsterRobot":2500,"MonsterPickaxe":2500,"MonsterRot":2500,"MonsterCrush":2500,"MonsterSkewer":2500,"VipTag":0,"CreatorTag":0,"BetaTag":0,"DayzeHat":0,"IceStaff":0,"MushroomHat":750,"EvilSantaCoat":1000,"EvilSantaHat":1000,"EvilSantaBeard":1000,"TinySnowman":0,"BlastElectric":1500,"BlastIce":1500,"BlastHole":1500,"BlastNuke":2000,"BlastBanana":1500,"BlastSlime":1500,"BlastFireworks":1500,"BlastBats":1500,"BlastGlitch":2000,"BlastTornado":2000,"HeadBandage":1000,"GauzePatch":1000,"Bandages":1000,"ElfOnHead":1000,"BananaOnHead":750,"PotHat":500,"WorkHardHat":1000,"SafetyGoggles":1000,"HiVisVest":1000,"Hammer":1000,"FlowerCrownDaisy":750,"PaperHat":500,"SkiGoggles":750,"ReindeerHug":1000,"Blush":500,"MonsterAuger":2500,"MonsterGrapple":2500,"MonsterBrute":2500};
var FALLBACK_BUNDLES = {"Cowboy":{"price":3000,"items":["OutlawHat","Moustache","OutlawVest","Revolver"],"coins":2500},"VIP":{"price":5000,"items":["VIPSuit","VIPFedora","VIPEyes","VIPTie","VipTag"],"coins":5000},"Boss":{"price":3000,"items":["SkiMask","IcedShades","IcedChain"],"coins":3000},"Nerd":{"price":4000,"items":["NerdGlasses","BuckTeeth","Pencil","Apple"],"coins":2500},"Santa":{"price":3000,"items":["SantaJacket","SantaCap","SantaFullBeard"],"coins":2500},"Snowman":{"price":3000,"items":["SnowTopHat","CarrotNose","SnowmanSuit"],"coins":2500},"Elf":{"price":3000,"items":["ElfHat","ElfEars","ElfTunic","ElfCandyCane"],"coins":2500},"Reaper":{"price":0,"items":["ReaperSkin","ReaperHood","SoulScythe"],"coins":0},"VoidWalker":{"price":0,"items":["VoidWalkerSkin","OrbitCrown","BlackHole"],"coins":0},"Dragon":{"price":0,"items":["DragonSkin","DragonHorns","DragonWings","DragonTail"],"coins":0},"OGPack":{"price":0,"items":["OGBadge","OGGlasses","OGMonkey"],"coins":0},"Bandage":{"price":3000,"items":["HeadBandage","GauzePatch","Bandages"],"coins":2500},"Construction":{"price":4000,"items":["WorkHardHat","SafetyGoggles","HiVisVest","Hammer"],"coins":2500},"EvilSanta":{"price":3000,"items":["EvilSantaCoat","EvilSantaHat","EvilSantaBeard"],"coins":2500}};
var FALLBACK_SKINS = "GrinnerAsh:Grinner:Common,GrinnerCoal:Grinner:Common,GrinnerMoss:Grinner:Common,GrinnerRust:Grinner:Common,GrinnerFrostbite:Grinner:Rare,GrinnerCharred:Grinner:Rare,GrinnerToxic:Grinner:Epic,GrinnerBoneKing:Grinner:Legendary,RobotCobalt:Robot:Common,RobotOlive:Robot:Common,RobotDesert:Robot:Common,RobotViolet:Robot:Common,RobotRustbucket:Robot:Rare,RobotHazard:Robot:Rare,RobotGlitch:Robot:Epic,RobotOverlord:Robot:Legendary,RotPallid:Rot:Common,RotBruised:Rot:Common,RotBog:Rot:Common,RotJaundice:Rot:Common,RotMummy:Rot:Rare,RotDrowned:Rot:Rare,RotSpore:Rot:Epic,RotRotKing:Rot:Legendary,CrushSlate:Crush:Common,CrushOxblood:Crush:Common,CrushDune:Crush:Common,CrushPine:Crush:Common,CrushGranite:Crush:Rare,CrushMolten:Crush:Rare,CrushThunder:Crush:Epic,CrushExecutioner:Crush:Legendary,PickaxeSnow:Pickaxe:Common,PickaxeMidnight:Pickaxe:Common,PickaxeGrizzly:Pickaxe:Common,PickaxeGinger:Pickaxe:Common,PickaxeGoldRush:Pickaxe:Rare,PickaxeObsidian:Pickaxe:Rare,PickaxeAmethyst:Pickaxe:Epic,PickaxeGeode:Pickaxe:Legendary";

// ---------------------------------------------------------------------------------------------------
// Shared helpers for the game's functions
// ---------------------------------------------------------------------------------------------------
var DAY_MS = 24 * 60 * 60 * 1000;
var GAME_EPOCH = Date.UTC(2026, 0, 1);      // GillaQuests.Day counts days from 2026-01-01 UTC
var ACCOUNT_KEY = "Gilla.Account";          // user internal data: xp, quests, advent, daily, op ids, stash...
var STREAK_KEY = "Gilla.Streak";            // user internal data: the win streak
var SKINS_KEY = "Gilla.Skins";              // user internal data: the day's skin shop pick and the worn skins
var KIND_NAMES = ["REGULAR", "MONSTER", "SPLASH", "SANDBOX", "PVP"];

function questDay() { return Math.floor((now() - GAME_EPOCH) / DAY_MS); }
function utcDay() { return Math.floor(now() / DAY_MS); }
function nextMidnight() { return (utcDay() + 1) * DAY_MS; }
function int(v) { var n = Math.floor(Number(v) || 0); return isFinite(n) ? n : 0; }
function has(list, x) { return !!list && list.indexOf(x) >= 0; }
function addTo(list, x) { if (list.indexOf(x) < 0) list.push(x); }
function dropFrom(list, x) { var i = list.indexOf(x); while (i >= 0) { list.splice(i, 1); i = list.indexOf(x); } }
function keepLast(list, most) { if (list.length > most) list.splice(0, list.length - most); }

function readInternal(id, keys) {
    var r = server.GetUserInternalData({ PlayFabId: id, Keys: keys });
    return (r && r.Data) || {};
}

function valOf(data, key, fallback) {
    return data && data[key] && data[key].Value ? pollParse(data[key].Value, fallback) : fallback;
}

function writeInternal(id, key, obj) {
    var d = {};
    d[key] = JSON.stringify(obj);
    server.UpdateUserInternalData({ PlayFabId: id, Data: d });
}

function removeInternal(id, key) {
    server.UpdateUserInternalData({ PlayFabId: id, KeysToRemove: [key] });
}

// 32-bit multiply (Math.imul is ES2015: not used).
function imul32(a, b) {
    var ah = (a >>> 16) & 0xffff, al = a & 0xffff, bh = (b >>> 16) & 0xffff, bl = b & 0xffff;
    return ((al * bl) + ((((ah * bl + al * bh) & 0xffff) << 16) >>> 0)) | 0;
}

// A stable 0..1 number for a text (the day's skin pick).
function hash01(text) {
    var h = 2166136261;
    for (var i = 0; i < text.length; i++) h = imul32(h ^ text.charCodeAt(i), 16777619) >>> 0;
    return (h >>> 0) / 4294967296;
}

// ---- the catalog: the legacy catalog when it can be read, else the copy above ----
var catalogCache = null;

function catalog() {
    if (catalogCache) return catalogCache;
    var c = { items: {}, bundles: {}, skins: [], live: false };
    try {
        var r = server.GetCatalogItems({ CatalogVersion: CATALOG });
        var all = (r && r.Catalog) || [];
        for (var i = 0; i < all.length; i++) {
            var it = all[i];
            var price = (it.VirtualCurrencyPrices && it.VirtualCurrencyPrices[COIN_CODE]) || 0;
            if (it.ItemClass === "MonsterSkin") {
                var cd = pollParse(it.CustomData, {});
                c.skins.push({ id: it.ItemId, monster: String(cd.monster || ""), rarity: String(cd.rarity || "Common") });
            } else if (it.Bundle && it.Bundle.BundledItems && it.Bundle.BundledItems.length) {
                c.bundles[it.ItemId] = { price: price, items: it.Bundle.BundledItems,
                    coins: (it.Bundle.BundledVirtualCurrencies && it.Bundle.BundledVirtualCurrencies[COIN_CODE]) || 0 };
            }
            c.items[it.ItemId] = { price: price, cls: it.ItemClass || "" };
        }
        if (all.length > 0) {
            c.live = true;
            catalogCache = c;
            return c;
        }
    } catch (e) {
        log.info("the legacy catalog can't be read (" + said(e) + "): using the copy in the script");
    }
    c = { items: {}, bundles: {}, skins: [], live: false };
    for (var id in FALLBACK_PRICES) if (FALLBACK_PRICES.hasOwnProperty(id)) c.items[id] = { price: FALLBACK_PRICES[id], cls: "" };
    for (var b in FALLBACK_BUNDLES) {
        if (!FALLBACK_BUNDLES.hasOwnProperty(b)) continue;
        c.bundles[b] = FALLBACK_BUNDLES[b];
        c.items[b] = { price: FALLBACK_BUNDLES[b].price, cls: "Bundle" };
    }
    var rows = FALLBACK_SKINS.split(",");
    for (var k = 0; k < rows.length; k++) {
        var p = rows[k].split(":");
        if (p.length === 3) {
            c.skins.push({ id: p[0], monster: p[1], rarity: p[2] });
            c.items[p[0]] = { price: 0, cls: "MonsterSkin" };
        }
    }
    catalogCache = c;
    return c;
}

function inCatalog(id) { return !!catalog().items[id]; }

// What an item costs in coins: its catalog CO price, else COIN_PRICES (by sku, then by item). 0: not sold.
function coinPriceOf(item, sku) {
    var c = catalog().items[item];
    if (c && c.price > 0) return c.price;
    if (sku && COIN_PRICES[sku] > 0) return COIN_PRICES[sku];
    if (COIN_PRICES[item] > 0) return COIN_PRICES[item];
    return 0;
}

// ---- the account: inventory and balances (either economy) and what the server keeps on it ----
function staffTagList() {
    var out = [];
    for (var s in ROLE_TAGS) if (ROLE_TAGS.hasOwnProperty(s)) for (var i = 0; i < ROLE_TAGS[s].length; i++) addTo(out, ROLE_TAGS[s][i]);
    return out;
}

function accountBlank() {
    return { xp: 0, qd: 0, qc: [], adv: 0, dd: -1, ops: [], serial: 0, proofs: {}, stash: [], extra: [], skus: [], ed: 0, en: 0 };
}

function streakBlank() {
    return { s: 0, best: 0, lost: 0, lostAt: 0, buys: 0, stake: "", stakeAt: 0, hunts: [], ops: [] };
}

function fill(obj, blank) {
    for (var k in blank) if (blank.hasOwnProperty(k) && (obj[k] === undefined || obj[k] === null)) obj[k] = blank[k];
    return obj;
}

// ctx: { inv, has{}, coins, bolts, acct, streak, skins, dirty{}, ... }
function load() {
    var ctx = { dirty: {}, given: 0, serial: 0, puts: 0, dailyGiven: 0, boughtStreak: 0, vouched: 0, vouchesBad: 0, streakRefused: "" };
    ctx.inv = inventoryOf(currentPlayerId);
    var vc = (ctx.inv && ctx.inv.VirtualCurrency) || {};
    ctx.coins = vc[COIN_CODE] || 0;
    ctx.bolts = vc[BOLT_CODE] || 0;
    ctx.has = {};
    var items = (ctx.inv && ctx.inv.Inventory) || [];
    for (var i = 0; i < items.length; i++) {
        if (!items[i].CatalogVersion || items[i].CatalogVersion === CATALOG) ctx.has[items[i].ItemId] = true;
    }
    var d = readInternal(currentPlayerId, [ACCOUNT_KEY, STREAK_KEY, SKINS_KEY, STARTED_KEY]);
    ctx.acct = fill(valOf(d, ACCOUNT_KEY, {}) || {}, accountBlank());
    ctx.streak = fill(valOf(d, STREAK_KEY, {}) || {}, streakBlank());
    ctx.skins = valOf(d, SKINS_KEY, {}) || {};
    if (!ctx.skins.worn) ctx.skins.worn = {};
    ctx.started = !!(d[STARTED_KEY] && d[STARTED_KEY].Value);
    return ctx;
}

function save(ctx) {
    var d = {};
    var any = false;
    if (ctx.dirty.acct) { d[ACCOUNT_KEY] = JSON.stringify(ctx.acct); any = true; }
    if (ctx.dirty.streak) { d[STREAK_KEY] = JSON.stringify(ctx.streak); any = true; }
    if (ctx.dirty.skins) { d[SKINS_KEY] = JSON.stringify(ctx.skins); any = true; }
    if (ctx.dirty.started) { d[STARTED_KEY] = String(now()); any = true; }
    if (any) server.UpdateUserInternalData({ PlayFabId: currentPlayerId, Data: d });
    ctx.dirty = {};
}

function owns(ctx, id) {
    return !!ctx.has[id] || has(ctx.acct.extra, id) || has(ctx.acct.skus, id);
}

// A bundle sku is owned when it was bought here, or every one of its things is owned.
function ownsSku(ctx, sku) {
    if (has(ctx.acct.skus, sku)) return true;
    if (BUNDLES[sku]) {
        var items = bundleItems(sku);
        if (!items.length) return false;
        for (var i = 0; i < items.length; i++) if (!owns(ctx, items[i])) return false;
        return true;
    }
    if (SKU_ITEMS[sku]) return owns(ctx, SKU_ITEMS[sku]);
    return false;
}

function bundleItems(sku) {
    var info = BUNDLES[sku];
    if (!info) return [];
    var c = info.bundle ? catalog().bundles[info.bundle] : null;
    var items = (c && c.items) ? c.items.slice(0) : (info.items || []).slice(0);
    if (info.tag) addTo(items, info.tag);
    return items;
}

// Coins (CO) or bolts (BO): taken (n > 0) from this account. Refused (thrown) when it hasn't got them.
function pay(ctx, code, n, short) {
    n = int(n);
    if (n <= 0) return;
    var have = code === COIN_CODE ? ctx.coins : ctx.bolts;
    if (have < n) throw refuse(short);
    giveCurrency(currentPlayerId, code, -n);
    if (code === COIN_CODE) ctx.coins -= n; else ctx.bolts -= n;
}

function give(ctx, code, n) {
    n = int(n);
    if (!n) return;
    giveCurrency(currentPlayerId, code, n);
    if (code === COIN_CODE) ctx.coins = Math.max(0, ctx.coins + n); else ctx.bolts = Math.max(0, ctx.bolts + n);
}

// Things put on the account: catalog items into the inventory (either economy); things the catalog doesn't
// have are kept in the account's internal data ("extra"), so the game still owns them.
function grant(ctx, ids) {
    var legacy = [];
    for (var i = 0; i < ids.length; i++) {
        var id = ids[i];
        if (!id || owns(ctx, id)) continue;
        if (!inCatalog(id)) {
            addTo(ctx.acct.extra, id);
            ctx.dirty.acct = true;
        } else if (ctx.inv && ctx.inv.v2) {
            v2Change(ctx.inv.entity, id, 1);
        } else {
            legacy.push(id);
        }
        ctx.has[id] = true;
    }
    if (legacy.length) server.GrantItemsToUser({ PlayFabId: currentPlayerId, CatalogVersion: CATALOG, ItemIds: legacy });
}

// The price, then the things: if giving them fails, the coins go back.
function buyWith(ctx, code, price, ids, short) {
    pay(ctx, code, price, short);
    try {
        grant(ctx, ids);
    } catch (e) {
        log.error("granting " + ids.join(",") + " after taking " + price + " " + code + ": " + said(e) + " (given back)");
        give(ctx, code, price);
        throw refuse("couldn't give it");
    }
}

function xpBoosted(ctx) {
    for (var sku in BUNDLES) if (BUNDLES.hasOwnProperty(sku) && BUNDLES[sku].xpBoost && ownsSku(ctx, sku)) return true;
    return false;
}

function addXp(ctx, n) {
    n = int(n);
    if (n > 0 && xpBoosted(ctx)) n = Math.floor((n * 3 + 1) / 2);
    ctx.acct.xp = Math.max(0, int(ctx.acct.xp) + n);
    ctx.dirty.acct = true;
}

function dailyCoinsFor(ctx) {
    var most = DAILY_COINS;
    for (var sku in BUNDLES) if (BUNDLES.hasOwnProperty(sku) && BUNDLES[sku].daily > most && ownsSku(ctx, sku)) most = BUNDLES[sku].daily;
    return most;
}

// Everything the account owns, as the game's owned list (Coins, ModMenuAccess, MonsterChoice, NameTitles read it).
function ownedList(ctx) {
    var out = [];
    var tags = staffTagList();
    for (var id in ctx.has) if (ctx.has.hasOwnProperty(id) && ctx.has[id] && !has(tags, id)) addTo(out, id);
    for (var i = 0; i < ctx.acct.extra.length; i++) addTo(out, ctx.acct.extra[i]);
    for (var sku in BUNDLES) if (BUNDLES.hasOwnProperty(sku) && ownsSku(ctx, sku)) addTo(out, sku);
    for (var k = 0; k < ctx.acct.skus.length; k++) addTo(out, ctx.acct.skus[k]);
    var roles = roleList(rolesOf(currentPlayerId));
    for (var r = 0; r < roles.length; r++) {
        var t = ROLE_TAGS[roles[r]] || [];
        for (var j = 0; j < t.length; j++) addTo(out, t[j]);
    }
    return out;
}

function streakBackLeft(st) {
    if (st.lost < STREAK_BUYABLE_FROM || !st.lostAt) return 0;
    return Math.max(0, st.lostAt + STREAK_BACK_MS - now());
}

function streakTier(st) { return Math.min(2, Math.floor(int(st.buys) / 3)); }

// GillaCloud.Reply: the account as the server has it.
function stateReply(ctx, refused) {
    var st = ctx.streak;
    var left = streakBackLeft(st);
    var backSku = STREAK_BACK_SKUS[streakTier(st)];
    var qd = questDay();
    var reply = {
        player: currentPlayerId,
        day: qd,
        coins: ctx.coins,
        bolts: ctx.bolts,
        xp: int(ctx.acct.xp),
        owned: ownedList(ctx),
        claimed: ctx.acct.qd === qd ? ctx.acct.qc : [],
        advent: int(ctx.acct.adv),
        dailyGiven: ctx.dailyGiven,
        nextDaily: nextMidnight(),
        given: ctx.given,
        serial: ctx.serial,
        puts: ctx.puts,
        streak: int(st.s),
        streakBest: int(st.best),
        streakLost: left > 0 ? int(st.lost) : 0,
        streakBuys: int(st.buys),
        boughtStreak: ctx.boughtStreak,
        streakBackLeft: left,
        streakBackSku: backSku,
        streakBackUsd: (COIN_PRICES[backSku] || 0) + " COINS",
        streakRefused: ctx.streakRefused,
        vouched: ctx.vouched,
        vouchesBad: ctx.vouchesBad
    };
    if (refused) reply.refused = refused;
    return reply;
}

// Runs one of the game's account functions: load, body (may throw refuse("...")), save, answer the account.
function accountCall(name, body) {
    var ctx;
    try {
        ctx = load();
    } catch (e) {
        log.error(name + ": reading the account: " + said(e));
        return { refused: "the server couldn't read your account" };
    }
    var refused = "";
    try {
        refused = body(ctx) || "";
    } catch (e) {
        if (e && e.refused) {
            refused = e.refused;
        } else {
            log.error(name + ": " + said(e));
            refused = "server-error";
        }
    }
    try {
        save(ctx);
    } catch (e) {
        log.error(name + ": saving the account: " + said(e));
    }
    return stateReply(ctx, refused);
}

// An op id the game sends so a resent op is done once: the earlier result (or null when it's new).
function seenOp(ctx, op) {
    if (!op) return null;
    for (var i = 0; i < ctx.acct.ops.length; i++) if (ctx.acct.ops[i].o === op) return ctx.acct.ops[i];
    return null;
}

function markOp(ctx, op, serial) {
    if (!op) return;
    ctx.acct.ops.push({ o: String(op).substring(0, 40), s: serial || 0 });
    keepLast(ctx.acct.ops, 60);
    ctx.dirty.acct = true;
}

function newSerial(ctx, item) {
    ctx.acct.serial = int(ctx.acct.serial) + 1;
    ctx.acct.proofs[String(ctx.acct.serial)] = item;
    var keys = [];
    for (var k in ctx.acct.proofs) if (ctx.acct.proofs.hasOwnProperty(k)) keys.push(Number(k));
    if (keys.length > 300) {
        keys.sort(function (a, b) { return a - b; });
        for (var i = 0; i < keys.length - 300; i++) {
            if (!has(ctx.acct.stash, keys[i])) delete ctx.acct.proofs[String(keys[i])];
        }
    }
    ctx.dirty.acct = true;
    return ctx.acct.serial;
}

function updateStreakStat(st) {
    try {
        server.UpdatePlayerStatistics({ PlayFabId: currentPlayerId, Statistics: [{ StatisticName: STREAK_STAT, Value: int(st.s) }] });
    } catch (e) {
        log.error("updating " + STREAK_STAT + ": " + said(e));
    }
}

// ---------------------------------------------------------------------------------------------------
// GetState and the queue's ops (GillaCloud.TurnWave): each answers GillaCloud.Reply
// ---------------------------------------------------------------------------------------------------

// GetState: no args. The account; the day's coins once per UTC day; Economy v2's starting coins once.
handlers.GetState = function (args, context) {
    return accountCall("GetState", function (ctx) {
        if (ctx.inv && ctx.inv.v2 && !ctx.started) {
            give(ctx, COIN_CODE, STARTING_COINS);
            ctx.dirty.started = true;
        }
        var d = questDay();
        if (ctx.acct.dd !== d) {
            var n = dailyCoinsFor(ctx);
            give(ctx, COIN_CODE, n);
            ctx.acct.dd = d;
            ctx.dirty.acct = true;
            ctx.dailyGiven = n;
        }
        return "";
    });
};

// Earn { amount, op }: bolts earned in play (the recycler). Over EARN_MOST_PER_CALL / EARN_MOST_PER_DAY
// (0: no limit) the rest isn't paid: refused "pace-limit" / "day-limit", given = what was paid.
handlers.Earn = function (args, context) {
    args = args || {};
    return accountCall("Earn", function (ctx) {
        var n = int(args.amount);
        if (n < 1) return "bad-amount";
        if (seenOp(ctx, args.op)) { ctx.given = n; return ""; }
        var paid = n;
        var why = "";
        if (EARN_MOST_PER_CALL > 0 && paid > EARN_MOST_PER_CALL) { paid = EARN_MOST_PER_CALL; why = "pace-limit"; }
        var d = utcDay();
        if (ctx.acct.ed !== d) { ctx.acct.ed = d; ctx.acct.en = 0; }
        if (EARN_MOST_PER_DAY > 0 && ctx.acct.en + paid > EARN_MOST_PER_DAY) {
            paid = Math.max(0, EARN_MOST_PER_DAY - ctx.acct.en);
            why = "day-limit";
        }
        give(ctx, BOLT_CODE, paid);
        ctx.acct.en += paid;
        ctx.given = paid;
        markOp(ctx, args.op, 0);
        return why;
    });
};

// SpendBolts { item, op }: a bolt-shop item (BOLT_PRICES). Answers serial: the item's number.
handlers.SpendBolts = function (args, context) {
    args = args || {};
    return accountCall("SpendBolts", function (ctx) {
        var item = String(args.item || "");
        var price = BOLT_PRICES[item];
        if (!(price > 0)) return "not-for-sale";
        var done = seenOp(ctx, args.op);
        if (done) { ctx.serial = done.s; return ""; }
        pay(ctx, BOLT_CODE, price, "not-enough-bolts");
        ctx.serial = newSerial(ctx, item);
        markOp(ctx, args.op, ctx.serial);
        return "";
    });
};

// BuyXp { xp, op }: XP for bolts, one bolt each (x1.5 XP with an XP-boost bundle).
handlers.BuyXp = function (args, context) {
    args = args || {};
    return accountCall("BuyXp", function (ctx) {
        var n = int(args.xp);
        if (n < 1 || n > XP_MOST_PER_BUY) return "bad-amount";
        if (seenOp(ctx, args.op)) return "";
        pay(ctx, BOLT_CODE, n, "not-enough-bolts");
        addXp(ctx, n);
        markOp(ctx, args.op, 0);
        return "";
    });
};

// Buy { names: [...] }: cosmetics for coins, each at its catalog price (COIN_PRICES when it has none).
handlers.Buy = function (args, context) {
    args = args || {};
    return accountCall("Buy", function (ctx) {
        var names = args.names || [];
        if (typeof names === "string") names = names.split(",");
        var want = [];
        var total = 0;
        for (var i = 0; i < names.length && i < 50; i++) {
            var id = String(names[i] || "");
            if (!id || owns(ctx, id) || has(want, id)) continue;
            var price = coinPriceOf(id, null);
            if (price <= 0) return "not-for-sale";
            want.push(id);
            total += price;
        }
        if (!want.length) return "";
        buyWith(ctx, COIN_CODE, total, want, "not-enough-coins");
        return "";
    });
};

// A bundle for coins: its price less the share of what's owned already; its things (and tag) given.
function buyBundle(ctx, sku) {
    var info = BUNDLES[sku];
    if (!info) return "unknown-bundle";
    var items = bundleItems(sku);
    var cb = info.bundle ? catalog().bundles[info.bundle] : null;
    var price = (cb && cb.price > 0) ? cb.price : (COIN_PRICES[sku] || 0);
    if (price <= 0) return "not-for-sale";
    var missing = [];
    var all = 0, left = 0;
    for (var i = 0; i < items.length; i++) {
        var p = coinPriceOf(items[i], null);
        all += p;
        if (!owns(ctx, items[i])) { missing.push(items[i]); left += p; }
    }
    if (!missing.length) {
        if (!has(ctx.acct.skus, sku)) { ctx.acct.skus.push(sku); ctx.dirty.acct = true; }
        return "already-owned";
    }
    if (all > 0 && left < all) price = Math.max(1, Math.round(price * left / all));
    buyWith(ctx, COIN_CODE, price, missing, "not-enough-coins");
    addTo(ctx.acct.skus, sku);
    ctx.dirty.acct = true;
    if (BUNDLE_GIVES_COINS && cb && cb.coins > 0) give(ctx, COIN_CODE, cb.coins);
    return "";
}

// BuyBundle { bundle }: the game's bundle name (CosmeticCatalog.Bundle.name).
handlers.BuyBundle = function (args, context) {
    args = args || {};
    return accountCall("BuyBundle", function (ctx) {
        var name = String(args.bundle || "");
        for (var sku in BUNDLES) if (BUNDLES.hasOwnProperty(sku) && BUNDLES[sku].name === name) return buyBundle(ctx, sku);
        return "unknown-bundle";
    });
};

// A lost win streak bought back for coins: the streak lost is put back on top of the one now.
function buyStreakBack(ctx, sku) {
    var st = ctx.streak;
    if (streakBackLeft(st) <= 0) return "nothing-to-buy-back";
    if (STREAK_BACK_SKUS.indexOf(sku) < streakTier(st)) return "price-changed";
    var price = COIN_PRICES[sku] || 0;
    if (price <= 0) return "not-for-sale";
    pay(ctx, COIN_CODE, price, "not-enough-coins");
    var back = int(st.lost);
    st.s = int(st.s) + back;
    st.best = Math.max(int(st.best), st.s);
    st.lost = 0;
    st.lostAt = 0;
    st.buys = int(st.buys) + 1;
    ctx.dirty.streak = true;
    ctx.boughtStreak = back;
    updateStreakStat(st);
    return "";
}

// BuyAddon { sku }: anything the stands sell, for coins. Answers GillaCloud.Reply (refused "" when bought).
handlers.BuyAddon = function (args, context) {
    args = args || {};
    var sku = String(args.sku || "");
    return accountCall("BuyAddon", function (ctx) {
        if (has(COIN_PACK_SKUS, sku)) return "coin packs aren't sold: coins come from playing";
        for (var r in SKIN_SKUS) if (SKIN_SKUS.hasOwnProperty(r) && SKIN_SKUS[r] === sku) return "skins are bought with BuySkin";
        if (has(STREAK_BACK_SKUS, sku)) return buyStreakBack(ctx, sku);
        if (BUNDLES[sku]) return buyBundle(ctx, sku);
        var item = SKU_ITEMS[sku];
        if (!item) return "unknown-sku";
        if (owns(ctx, item)) return "already-owned";
        var price = coinPriceOf(item, sku);
        if (price <= 0) return "not-for-sale";
        buyWith(ctx, COIN_CODE, price, [item], "not-enough-coins");
        return "";
    });
};

// OwnerGive { coins, bolts, xp }: the owner menu's own give (owners and devs only), on the caller's account.
handlers.OwnerGive = function (args, context) {
    args = args || {};
    if (!rolesOf(currentPlayerId).ownerMenu) return notStaff("OwnerGive");
    return accountCall("OwnerGive", function (ctx) {
        give(ctx, COIN_CODE, args.coins);
        give(ctx, BOLT_CODE, args.bolts);
        var xp = int(args.xp);
        if (xp) {
            if (Math.abs(xp) > MOST_GIVEN) return "that is too much at once";
            ctx.acct.xp = Math.max(0, int(ctx.acct.xp) + xp);
            ctx.dirty.acct = true;
        }
        return "";
    });
};

// RedeemPurchases { skus: [...] }: the game asks the server to redeem Meta store purchases. There's no Meta
// store here: what's owned already answers "", anything else "no-real-money".
handlers.RedeemPurchases = function (args, context) {
    args = args || {};
    return accountCall("RedeemPurchases", function (ctx) {
        var skus = args.skus || [];
        for (var i = 0; i < skus.length; i++) if (!ownsSku(ctx, String(skus[i]))) return "no-real-money";
        return "";
    });
};

// The three quests of a day, as GillaQuests.Pick chooses them (pool indices).
function questPicks(d, withRetired) {
    var order = [];
    for (var i = 0; i < QUEST_XP.length; i++) order.push(i);
    var seed = (imul32(d, 0x9E3779B1 | 0) >>> 0);
    seed = (seed + 12345) >>> 0;
    for (var k = order.length - 1; k > 0; k--) {
        seed = (imul32(seed, 1664525) + 1013904223) >>> 0;
        var j = seed % (k + 1);
        var tmp = order[k];
        order[k] = order[j];
        order[j] = tmp;
    }
    var out = [];
    var recycle = false;
    for (var n = 0; n < order.length && out.length < 3; n++) {
        var q = order[n];
        if (!withRetired && has(QUEST_RETIRED, q)) continue;
        var isRecycle = q < QUEST_RECYCLE_STATS;
        if (isRecycle && recycle) continue;
        recycle = recycle || isRecycle;
        out.push(q);
    }
    return out;
}

// ClaimQuest { day, quest }: one of today's quests (quest = its GillaQuests.Pool index): QUEST_COINS and its XP.
handlers.ClaimQuest = function (args, context) {
    args = args || {};
    return accountCall("ClaimQuest", function (ctx) {
        var d = int(args.day);
        var q = int(args.quest);
        if (d !== questDay()) return "wrong-day";
        if (q < 0 || q >= QUEST_XP.length) return "bad-quest";
        if (!has(questPicks(d, false), q) && !has(questPicks(d, true), q)) return "not-today";
        if (ctx.acct.qd !== d) { ctx.acct.qd = d; ctx.acct.qc = []; }
        if (has(ctx.acct.qc, q)) return "claimed";
        ctx.acct.qc.push(q);
        ctx.dirty.acct = true;
        give(ctx, COIN_CODE, QUEST_COINS);
        addXp(ctx, QUEST_XP[q]);
        return "";
    });
};

// OpenAdvent { door }: an advent door (11..25) from midnight UTC on its December day: its gift (ADVENT_GIFTS).
handlers.OpenAdvent = function (args, context) {
    args = args || {};
    return accountCall("OpenAdvent", function (ctx) {
        var door = int(args.door);
        if (door < 11 || door > 25) return "bad";
        if ((int(ctx.acct.adv) >> door) & 1) return "open";
        if (now() < Date.UTC(ADVENT_YEAR, 11, door)) return "not-yet";
        var gift = ADVENT_GIFTS[door - 11];
        if (gift[0] === "coins") give(ctx, COIN_CODE, gift[1]);
        else if (gift[0] === "bolts") give(ctx, BOLT_CODE, gift[1]);
        else if (gift[0] === "xp") addXp(ctx, gift[1]);
        else grant(ctx, [gift[1]]);
        ctx.acct.adv = int(ctx.acct.adv) | (1 << door);
        ctx.dirty.acct = true;
        return "";
    });
};

// A hunt's result for the win streak. vouches are counted, not checked (no anti-cheat).
function streakResult(ctx, result, hunt, vouches, op) {
    var st = ctx.streak;
    hunt = String(hunt || "").substring(0, 120);
    if (!hunt) { ctx.streakRefused = "no-hunt"; return ""; }
    for (var i = 0; i < st.ops.length; i++) if (st.ops[i] === op) return "";
    if (has(st.hunts, hunt)) { ctx.streakRefused = "counted-already"; return ""; }
    var before = int(st.s);
    if (result === "won") {
        st.s = before + 1;
        st.best = Math.max(int(st.best), st.s);
    } else if (result === "lost") {
        if (before >= STREAK_BUYABLE_FROM && !(streakBackLeft(st) > 0 && int(st.lost) > before)) {
            st.lost = before;
            st.lostAt = now();
        }
        st.s = 0;
    } else if (result !== "void") {
        ctx.streakRefused = "bad-result";
        return "";
    }
    if (st.stake === hunt) { st.stake = ""; st.stakeAt = 0; }
    st.hunts.push(hunt);
    keepLast(st.hunts, 30);
    if (op) { st.ops.push(String(op).substring(0, 40)); keepLast(st.ops, 30); }
    ctx.vouched = (vouches && vouches.length) || 0;
    ctx.vouchesBad = 0;
    ctx.dirty.streak = true;
    if (st.s !== before) updateStreakStat(st);
    return "";
}

// HuntStake { hunt }: a counting hunt started with you in it (kept; a hunt never settled is just let go).
handlers.HuntStake = function (args, context) {
    args = args || {};
    return accountCall("HuntStake", function (ctx) {
        var hunt = String(args.hunt || "").substring(0, 120);
        if (!hunt) return "no-hunt";
        ctx.streak.stake = hunt;
        ctx.streak.stakeAt = now();
        ctx.dirty.streak = true;
        return "";
    });
};

// HuntResult { result: "won" | "lost" | "void", hunt, vouches: [...], op }.
handlers.HuntResult = function (args, context) {
    args = args || {};
    return accountCall("HuntResult", function (ctx) {
        return streakResult(ctx, String(args.result || ""), args.hunt, args.vouches || [], args.op);
    });
};

// PlayedRound {} or { won } or { won, hunt, op }: a round played to the end; with a hunt, its streak result.
handlers.PlayedRound = function (args, context) {
    args = args || {};
    return accountCall("PlayedRound", function (ctx) {
        if (!args.hunt) return "";
        return streakResult(ctx, args.won === true ? "won" : "lost", args.hunt, [], args.op);
    });
};

// StashPut { serial, serials: [...] }: numbered things put in the stash. Answers puts: how many were taken.
handlers.StashPut = function (args, context) {
    args = args || {};
    return accountCall("StashPut", function (ctx) {
        var list = args.serials && args.serials.length ? args.serials : [args.serial];
        var n = 0;
        for (var i = 0; i < list.length && i < 20; i++) {
            var s = int(list[i]);
            if (s < 1) continue;
            if (!has(ctx.acct.stash, s)) ctx.acct.stash.push(s);
            n++;
        }
        keepLast(ctx.acct.stash, 200);
        ctx.dirty.acct = true;
        ctx.puts = Math.max(1, n);
        return "";
    });
};

// StashTake { item }: a numbered thing of that kind out of the stash. Answers serial (a stashed one of that
// kind, else a new number: no anti-cheat).
handlers.StashTake = function (args, context) {
    args = args || {};
    return accountCall("StashTake", function (ctx) {
        var item = String(args.item || "");
        if (!item) return "bad-item";
        for (var i = 0; i < ctx.acct.stash.length; i++) {
            var s = ctx.acct.stash[i];
            if (ctx.acct.proofs[String(s)] === item) {
                ctx.acct.stash.splice(i, 1);
                ctx.dirty.acct = true;
                ctx.serial = s;
                return "";
            }
        }
        ctx.serial = newSerial(ctx, item);
        return "";
    });
};

// ---------------------------------------------------------------------------------------------------
// Monster skins: the day's skin shop (GillaMonsterSkins), for coins
// ---------------------------------------------------------------------------------------------------

function skinById(id) {
    var all = catalog().skins;
    for (var i = 0; i < all.length; i++) if (all[i].id === id) return all[i];
    return null;
}

function rarityName(r) {
    for (var i = 0; i < SKIN_RARITIES.length; i++) if (SKIN_RARITIES[i].toLowerCase() === String(r || "").toLowerCase()) return SKIN_RARITIES[i];
    return "Common";
}

function skinPriceLabel(rarity) { return (SKIN_PRICES[rarityName(rarity)] || 0) + " COINS"; }

// Each skin's weight: its rarity's rate shared among that rarity's skins.
function skinWeights() {
    var all = catalog().skins;
    var count = {};
    for (var i = 0; i < all.length; i++) { var r = rarityName(all[i].rarity); count[r] = (count[r] || 0) + 1; }
    var w = {};
    for (var k = 0; k < all.length; k++) {
        var rr = rarityName(all[k].rarity);
        w[all[k].id] = (SKIN_RATES[rr] || 0) / count[rr];
    }
    return w;
}

// The day's skin: picked once a UTC day for this player among the skins they don't own (so never a dupe).
function skinOfToday(ctx) {
    var day = utcDay();
    var rec = ctx.skins;
    if (rec.day === day && (rec.skin === "" || skinById(rec.skin))) return rec.skin;
    var all = catalog().skins;
    var w = skinWeights();
    var total = 0;
    var open = [];
    for (var i = 0; i < all.length; i++) if (!owns(ctx, all[i].id)) { open.push(all[i]); total += w[all[i].id]; }
    var pick = "";
    if (open.length) {
        var x = hash01(upper(currentPlayerId) + ":" + day) * total;
        pick = open[open.length - 1].id;
        for (var k = 0; k < open.length; k++) {
            x -= w[open[k].id];
            if (x < 0) { pick = open[k].id; break; }
        }
    }
    rec.day = day;
    rec.skin = pick;
    ctx.dirty.skins = true;
    return pick;
}

// GillaMonsterSkins.Answer.
function skinAnswer(ctx, refused, bought) {
    var all = catalog().skins;
    var today = skinOfToday(ctx);
    var mine = [];
    for (var i = 0; i < all.length; i++) if (owns(ctx, all[i].id)) mine.push(all[i].id);
    var worn = [];
    for (var m in ctx.skins.worn) {
        if (ctx.skins.worn.hasOwnProperty(m) && ctx.skins.worn[m] && has(mine, ctx.skins.worn[m])) worn.push({ monster: m, skin: ctx.skins.worn[m] });
    }
    var w = skinWeights();
    var openBy = {}, openAll = 0;
    for (var k = 0; k < all.length; k++) {
        if (owns(ctx, all[k].id)) continue;
        var r = rarityName(all[k].rarity);
        openBy[r] = (openBy[r] || 0) + w[all[k].id];
        openAll += w[all[k].id];
    }
    var prices = [], odds = [], rates = [];
    for (var n = 0; n < SKIN_RARITIES.length; n++) {
        var rn = SKIN_RARITIES[n];
        var lower = rn.toLowerCase();
        prices.push({ rarity: lower, usd: skinPriceLabel(rn), sku: SKIN_SKUS[lower] });
        rates.push({ rarity: lower, chance: SKIN_RATES[rn] || 0 });
        odds.push({ rarity: lower, chance: openAll > 0 ? Math.round(1000 * (openBy[rn] || 0) / openAll) / 10 : 0 });
    }
    var offers = [];
    for (var o = 0; o < all.length; o++) {
        var ro = rarityName(all[o].rarity);
        offers.push({ id: all[o].id, rarity: ro.toLowerCase(), usd: skinPriceLabel(ro), sku: SKIN_SKUS[ro.toLowerCase()], price: SKIN_PRICES[ro] || 0 });
    }
    var s = today ? skinById(today) : null;
    var rarity = s ? rarityName(s.rarity) : "Common";
    var shop = {
        monster: s ? s.monster : (all.length ? all[0].monster : "Grinner"),
        skin: today || "",
        rarity: rarity.toLowerCase(),
        usd: skinPriceLabel(rarity),
        sku: SKIN_SKUS[rarity.toLowerCase()],
        price: SKIN_PRICES[rarity] || 0,
        day: utcDay(),
        prices: prices,
        bought: !!today && owns(ctx, today),
        nextMs: Math.max(0, nextMidnight() - now()),
        odds: odds,
        rates: rates,
        all: offers
    };
    var a = { coins: ctx.coins, bolts: ctx.bolts, owned: ownedList(ctx), skins: mine, worn: worn, shop: shop };
    if (refused) a.refused = refused;
    if (bought) a.bought = bought;
    return a;
}

function skinCall(name, body) {
    var ctx;
    try {
        ctx = load();
    } catch (e) {
        log.error(name + ": reading the account: " + said(e));
        return { refused: "server", coins: -1 };
    }
    var refused = "", bought = "";
    try {
        var out = body(ctx) || {};
        refused = out.refused || "";
        bought = out.bought || "";
    } catch (e) {
        refused = (e && e.refused) || "server";
        if (!(e && e.refused)) log.error(name + ": " + said(e));
    }
    var answer;
    try {
        answer = skinAnswer(ctx, refused, bought);
    } catch (e) {
        log.error(name + ": answering: " + said(e));
        answer = { refused: refused || "server", coins: -1 };
    }
    try {
        save(ctx);
    } catch (e) {
        log.error(name + ": saving: " + said(e));
    }
    return answer;
}

// SkinShop: no args. The day's skin shop (coin prices by rarity: SKIN_PRICES), the skins owned and worn.
handlers.SkinShop = function (args, context) {
    return skinCall("SkinShop", function (ctx) { return {}; });
};

// BuySkin: the day's skin, bought for coins. Not called by the game yet: wire GillaMonsterSkins.Buy to it.
//   args:  { skin: "<the day's skin id, e.g. GrinnerAsh>" }   (optional; when given it must be today's skin)
//   reply: the same GillaMonsterSkins.Answer as SkinShop/EquipSkin:
//          { refused?, bought?: "<skin id>", coins, bolts, owned: [...], skins: [...], worn: [{monster, skin}],
//            shop: { monster, skin, rarity, usd, sku, price, day, prices, bought, nextMs, odds, rates, all } }
//   refused: ""/absent (bought: the skin is in skins, shop.bought true), "changed" (a new day's skin: look
//            again), "bought" (today's is bought already), "owned" (every skin is owned), "not-enough-coins",
//            "server" (something went wrong). The coins taken are SKIN_PRICES[<its rarity>].
handlers.BuySkin = function (args, context) {
    args = args || {};
    return skinCall("BuySkin", function (ctx) {
        var today = skinOfToday(ctx);
        if (!today) return { refused: "owned" };
        if (args.skin && String(args.skin) !== today) return { refused: "changed" };
        if (owns(ctx, today)) return { refused: "bought" };
        var s = skinById(today);
        var price = SKIN_PRICES[rarityName(s && s.rarity)] || 0;
        if (price <= 0) return { refused: "server" };
        buyWith(ctx, COIN_CODE, price, [today], "not-enough-coins");
        return { bought: today };
    });
};

// EquipSkin { monster, skin }: wear an owned skin on that monster ("" skin: take it off). refused "" when done.
handlers.EquipSkin = function (args, context) {
    args = args || {};
    return skinCall("EquipSkin", function (ctx) {
        var monster = String(args.monster || "");
        var skin = String(args.skin || "");
        if (!monster) return { refused: "no-monster" };
        if (!skin) {
            delete ctx.skins.worn[monster];
            ctx.dirty.skins = true;
            return {};
        }
        var s = skinById(skin);
        if (!s) return { refused: "no-such-skin" };
        if (s.monster !== monster) return { refused: "wrong-monster" };
        if (!owns(ctx, skin)) return { refused: "not-owned" };
        ctx.skins.worn[monster] = skin;
        ctx.dirty.skins = true;
        return {};
    });
};

// ---------------------------------------------------------------------------------------------------
// Win streaks: the vouching keys (StreakKeys) and the board (StreakTop)
// ---------------------------------------------------------------------------------------------------
var B64 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

function randomKey() {
    var bytes = [];
    for (var i = 0; i < 32; i++) bytes.push(Math.floor(Math.random() * 256));
    var out = "";
    for (var k = 0; k < bytes.length; k += 3) {
        var n = (bytes[k] << 16) | ((k + 1 < bytes.length ? bytes[k + 1] : 0) << 8) | (k + 2 < bytes.length ? bytes[k + 2] : 0);
        out += B64.charAt((n >> 18) & 63) + B64.charAt((n >> 12) & 63);
        if (k + 1 < bytes.length) out += B64.charAt((n >> 6) & 63);
        if (k + 2 < bytes.length) out += B64.charAt(n & 63);
    }
    return out;
}

// StreakKeys: no args. { vouchDay, now, vouchKey, vouchNext }: keys the headset signs its vouches with. The
// server doesn't check vouches (no anti-cheat), so these are just fresh random keys.
handlers.StreakKeys = function (args, context) {
    return { vouchDay: utcDay(), now: now(), vouchKey: randomKey(), vouchNext: randomKey() };
};

// StreakTop: no args. { top: [{ r, s, y, n }] }: the 100 best win streaks now (the WinStreak statistic).
handlers.StreakTop = function (args, context) {
    try {
        var r = server.GetLeaderboard({ StatisticName: STREAK_STAT, StartPosition: 0, MaxResultsCount: 100,
            ProfileConstraints: { ShowDisplayName: true } });
        var rows = (r && r.Leaderboard) || [];
        var top = [];
        for (var i = 0; i < rows.length; i++) {
            if (rows[i].StatValue < STREAK_TOP_FROM) continue;
            top.push({ r: (rows[i].Position || 0) + 1, s: rows[i].StatValue, y: upper(rows[i].PlayFabId) === upper(currentPlayerId) ? 1 : 0,
                n: clean(rows[i].DisplayName || (rows[i].Profile && rows[i].Profile.DisplayName) || "", 40) });
        }
        return { top: top };
    } catch (e) {
        log.error("StreakTop: " + said(e));
        return { top: [], refused: "no board" };
    }
};

// ---------------------------------------------------------------------------------------------------
// ModAction: the game's staff menu (ModMenu.Moderator, GillaBanHammer). Uses the same staff list (rolesOf).
// The game reads what's written from the target's read-only data: Muted / Kicked / Banned ("v1:<ms>" or
// "v1:perm", public) with MutedWhy / KickedWhy / BannedWhy, RoomKicked / RoomKickedFrom / RoomKickedWhy
// (private), and the closed codes from CLOSED_LIST_ACCOUNT's "ClosedCodes" ({"CODE":[until,"why"]}, public).
// ---------------------------------------------------------------------------------------------------
var MOD_TIMES = [5, 15, 60, 360, 1440, 10080];               // ModMenu.ModTimes (mute, kick)
var MOD_BAN_TIMES = [1440, 2880, 4320, 5760, 7200, 8640, 10080];   // ModMenu.ModBanDays
var CLOSE_TIMES = [30, 60, 360, 1440];                        // ModMenu.CloseTimes
var MOD_LIMITS_KEY = "Gilla.ModLimits";

function modLimited() {
    var d = readInternal(currentPlayerId, [MOD_LIMITS_KEY]);
    var times = recent(valOf(d, MOD_LIMITS_KEY, []), 60 * 60 * 1000);
    var t = now();
    if (times.length && t - times[times.length - 1] < 2000) return "too-fast";
    if (times.length >= MOD_ACTIONS_PER_HOUR) return "too-many";
    times.push(t);
    writeInternal(currentPlayerId, MOD_LIMITS_KEY, times);
    return "";
}

function closeCode(args, minutes, reason) {
    if (!isId(CLOSED_LIST_ACCOUNT)) return { refused: "bad-action" };
    var code = upper(clean(args.code, 20));
    if (!/^[A-Z0-9]{1,10}$/.test(code)) return { refused: "bad-code" };
    if (!has(CLOSE_TIMES, minutes)) return { refused: "bad-length" };
    var r = server.GetUserReadOnlyData({ PlayFabId: CLOSED_LIST_ACCOUNT, Keys: ["ClosedCodes"] });
    var list = valOf(r && r.Data, "ClosedCodes", {}) || {};
    var t = now();
    var kept = {}, count = 0;
    for (var c in list) {
        if (list.hasOwnProperty(c) && list[c] && list[c][0] > t && c !== code) { kept[c] = list[c]; count++; }
    }
    if (count >= CLOSED_CODES_MOST) return { refused: "too-many-codes" };
    var until = t + minutes * 60 * 1000;
    kept[code] = [until, reason];
    readOnly(CLOSED_LIST_ACCOUNT, { ClosedCodes: JSON.stringify(kept) }, true);
    return { did: "closecode", name: code, until: until };
}

// ModAction { action, player, minutes, reason, room } or { action: "closecode", code, minutes, reason }.
// Answers { did, name, until } or { refused } (the game's words: not-a-moderator, bad-player, ...).
// A "uid:<photon id>" player can't be looked up (no Photon binding here): refused "bad-player", with name
// "bad-player" too, which makes the game send it again by the player's PlayFab account.
handlers.ModAction = function (args, context) {
    args = args || {};
    var action = String(args.action || "");
    var me = rolesOf(currentPlayerId);
    if (!me.staffMenu) return { refused: "not-a-moderator" };
    var ownerOnly = action === "permban" || action === "reset" || action === "closecode";
    if (ownerOnly && !me.ownerMenu) return { refused: "not-an-owner" };
    var known = ["mute", "kick", "ban", "permban", "lobbykick", "reset", "closecode"];
    if (!has(known, action)) return { refused: "bad-action" };
    var minutes = int(args.minutes);
    var reason = clean(args.reason || "", 120);
    if (!reason) return { refused: "no-reason" };
    try {
        var limited;
        if (action === "closecode") {
            limited = modLimited();
            return limited ? { refused: limited } : closeCode(args, minutes, reason);
        }
        var player = String(args.player || "");
        if (player.indexOf("uid:") === 0) return { refused: "bad-player", name: "bad-player" };
        var target = upper(player);
        if (!isId(target)) return { refused: "bad-player" };
        if (target === upper(currentPlayerId)) return { refused: "yourself" };
        var them = rolesOf(target);
        if (them.owner) return { refused: "an-owner" };
        if (them.any && rank(them) >= rank(me)) return { refused: "a-moderator" };
        if ((action === "mute" || action === "kick") && !has(MOD_TIMES, minutes)) return { refused: "bad-length" };
        if (action === "ban" && !has(MOD_BAN_TIMES, minutes)) return { refused: "bad-length" };
        if (action === "lobbykick" && !clean(args.room || "", 80)) return { refused: "bad-room" };
        limited = modLimited();   // counted once the call is good (a refused one doesn't use up the limit)
        if (limited) return { refused: limited };
        var name = "";
        try {
            var info = server.GetUserAccountInfo({ PlayFabId: target });
            name = (info && info.UserInfo && info.UserInfo.TitleInfo && info.UserInfo.TitleInfo.DisplayName) || "";
        } catch (e) {
            return { refused: "no-such-player" };
        }
        var t = now();
        var until = t + minutes * 60 * 1000;
        if (action === "mute") {
            readOnly(target, { Muted: "v1:" + until }, true);
            readOnly(target, { MutedWhy: reason }, false);
        } else if (action === "kick") {
            readOnly(target, { Kicked: "v1:" + until }, true);
            readOnly(target, { KickedWhy: reason }, false);
        } else if (action === "ban" || action === "permban") {
            var ban = { PlayFabId: target, Reason: reason };
            if (action === "ban") ban.DurationInHours = Math.max(1, Math.ceil(minutes / 60));
            server.BanUsers({ Bans: [ban] });
            if (action === "permban") until = 0;
            readOnly(target, { Banned: action === "permban" ? "v1:perm" : "v1:" + until }, true);
            readOnly(target, { BannedWhy: reason }, false);
        } else if (action === "lobbykick") {
            var room = clean(args.room || "", 80);
            if (!room) return { refused: "bad-room" };
            until = t + LOBBY_KICK_MINUTES * 60 * 1000;
            readOnly(target, { RoomKicked: "v1:" + until, RoomKickedFrom: room, RoomKickedWhy: reason }, false);
        } else if (action === "reset") {
            var inv = inventoryOf(target);
            var vc = (inv && inv.VirtualCurrency) || {};
            if (vc[COIN_CODE] > 0) giveCurrency(target, COIN_CODE, -vc[COIN_CODE]);
            if (vc[BOLT_CODE] > 0) giveCurrency(target, BOLT_CODE, -vc[BOLT_CODE]);
            until = 0;
        }
        return { did: action, name: name, until: until };
    } catch (e) {
        if (e && e.refused) return { refused: e.refused };
        log.error("ModAction " + action + ": " + said(e));
        return { refused: "the server couldn't do that" };
    }
};

// ---------------------------------------------------------------------------------------------------
// OnlineReport { regular, monster, splash, sandbox, pvp, other, older, rooms, build }: players by game mode,
// kept in title internal data "Gilla.Online" (at most once a minute from anyone). Answers { ok }.
// ---------------------------------------------------------------------------------------------------
var ONLINE_KEY = "Gilla.Online";

handlers.OnlineReport = function (args, context) {
    args = args || {};
    try {
        var r = server.GetTitleInternalData({ Keys: [ONLINE_KEY] });
        var kept = pollParse(r && r.Data && r.Data[ONLINE_KEY], {}) || {};
        if (now() - (kept.at || 0) < ONLINE_REPORT_GAP_MS) return { ok: true, refused: "kept a moment ago" };
        var counts = {};
        var keys = ["regular", "monster", "splash", "sandbox", "pvp", "other", "older", "rooms", "build"];
        for (var i = 0; i < keys.length; i++) counts[keys[i]] = Math.max(0, Math.min(1000000, int(args[keys[i]])));
        server.SetTitleInternalData({ Key: ONLINE_KEY, Value: JSON.stringify({ at: now(), counts: counts }) });
        return { ok: true };
    } catch (e) {
        log.error("OnlineReport: " + said(e));
        return { ok: false, refused: "not kept" };
    }
};

// PollState: the game's name for Poll (the same args and answer).
handlers.PollState = function (args, context) {
    return handlers.Poll(args, context);
};

// ---------------------------------------------------------------------------------------------------
// Friends (GillaFriends / the friends board). Each player's lists are in their internal data "Gilla.Friends":
// { f: friends, i: asked me, o: I asked, b: I blocked, news: [{ t, k, id, n }], names: { id: name }, rl: [...] }.
// Where a friend is comes from their own user data "Presence" ("kind|code|taken|most|offline|ticks") and
// "Name", which the game writes itself.
// ---------------------------------------------------------------------------------------------------
var FRIENDS_KEY = "Gilla.Friends";
var NEWS_MOST = 30;

function friendsBlank() { return { f: [], i: [], o: [], b: [], news: [], names: {}, rl: [] }; }

function friendsOf(id) {
    return fill(valOf(readInternal(id, [FRIENDS_KEY]), FRIENDS_KEY, {}) || {}, friendsBlank());
}

function addNews(fr, kind, id, name) {
    fr.news.push({ t: now(), k: kind, id: id, n: name || "" });
    keepLast(fr.news, NEWS_MOST);
}

function nameOf(id) {
    try {
        var r = server.GetUserData({ PlayFabId: id, Keys: ["Name"] });
        var v = r && r.Data && r.Data.Name && r.Data.Name.Value;
        if (v) return clean(v, 40);
    } catch (e) { }
    return "";
}

// A "Presence" record: { on, kind, code, players, most } (null: none written).
function presenceOf(data) {
    var p = data && data.Presence && data.Presence.Value;
    if (!p) return null;
    var a = String(p).split("|");
    if (a.length < 6) return null;
    var ms = (Number(a[5]) - 621355968000000000) / 10000;   // .NET ticks to ms since 1970
    var on = now() - ms < PRESENCE_STALE_MS && a[4] !== "1";
    return { on: on, kind: Math.max(0, Math.min(4, int(a[0]))), code: on ? a[1] : "", players: int(a[2]), most: int(a[3]) };
}

function person(fr, id) { return { id: id, name: fr.names[id] || "" }; }

// FriendsState { page, quick }: the lists; where-they-are for one page of friends (none with quick).
handlers.FriendsState = function (args, context) {
    args = args || {};
    var me = upper(currentPlayerId);
    try {
        var fr = friendsOf(me);
        var pages = Math.max(1, Math.ceil(fr.f.length / FRIENDS_PAGE));
        var page = int(args.page);
        if (page < 0 || page >= pages) page = 0;
        var friends = [];
        for (var i = 0; i < fr.f.length; i++) {
            var id = fr.f[i];
            var row = { id: id, name: fr.names[id] || "", code: "", on: false, known: false, kind: 0, players: 0, most: 0 };
            if (!args.quick && Math.floor(i / FRIENDS_PAGE) === page) {
                try {
                    var u = server.GetUserData({ PlayFabId: id, Keys: ["Name", "Presence"] });
                    var d = (u && u.Data) || {};
                    if (d.Name && d.Name.Value) row.name = clean(d.Name.Value, 40);
                    var p = presenceOf(d);
                    row.known = true;
                    if (p) { row.on = p.on; row.code = p.code; row.kind = p.kind; row.players = p.players; row.most = p.most; }
                } catch (e) { }
            }
            friends.push(row);
        }
        var asking = [], asked = [], blocked = [];
        for (var a = 0; a < fr.i.length; a++) asking.push(person(fr, fr.i[a]));
        for (var o = 0; o < fr.o.length; o++) asked.push(person(fr, fr.o[o]));
        for (var b = 0; b < fr.b.length; b++) blocked.push(person(fr, fr.b[b]));
        return { friends: friends, asking: asking, asked: asked, blocked: blocked, inbox: fr.news, page: page, pages: pages, now: now(), refused: "" };
    } catch (e) {
        log.error("FriendsState: " + said(e));
        return { refused: "THE SERVER COULDN'T READ YOUR FRIENDS" };
    }
};

// One friend action: { id, name } (FriendAnswer also { yes }). body(me, id, mine, theirs, ctx) answers
// { did } or { refused }, and sets ctx.theirs = true when the other player's lists changed.
function friendAction(name, args, body) {
    args = args || {};
    var me = upper(currentPlayerId);
    var id = upper(String(args.id || ""));
    if (!isId(id)) return { refused: "bad-player" };
    try {
        var mine = friendsOf(me);
        mine.rl = recent(mine.rl, 60 * 60 * 1000);
        if (mine.rl.length >= FRIEND_ACTIONS_PER_HOUR) return { refused: "too-many" };
        var theirs;
        try {
            theirs = friendsOf(id);
        } catch (e) {
            return { refused: "no-such-player" };
        }
        var given = clean(args.name || "", 40);
        if (given && given !== "...") mine.names[id] = given;
        var ctx = { theirs: false, myName: null };
        ctx.me = function () { if (ctx.myName === null) ctx.myName = nameOf(me); return ctx.myName; };
        var out = body(me, id, mine, theirs, ctx) || {};
        if (out.refused) return out;
        mine.rl.push(now());
        writeInternal(me, FRIENDS_KEY, mine);
        if (ctx.theirs) {
            theirs.names[me] = ctx.me() || theirs.names[me] || "";
            writeInternal(id, FRIENDS_KEY, theirs);
        }
        out.name = mine.names[id] || "";
        return out;
    } catch (e) {
        log.error(name + ": " + said(e));
        return { refused: "server" };
    }
}

function unfriend(me, id, mine, theirs) {
    dropFrom(mine.f, id); dropFrom(mine.i, id); dropFrom(mine.o, id);
    dropFrom(theirs.f, me); dropFrom(theirs.i, me); dropFrom(theirs.o, me);
}

handlers.FriendAsk = function (args, context) {
    return friendAction("FriendAsk", args, function (me, id, mine, theirs, ctx) {
        if (id === me) return { refused: "cant" };
        if (has(mine.b, id)) return { refused: "you-blocked" };
        if (has(theirs.b, me)) return { refused: "cant" };
        if (has(mine.f, id)) return { refused: "already" };
        if (has(mine.o, id)) return { refused: "asked-already" };
        if (has(mine.i, id)) {
            if (mine.f.length >= FRIENDS_MOST || theirs.f.length >= FRIENDS_MOST) return { refused: "full" };
            unfriend(me, id, mine, theirs);
            mine.f.push(id); theirs.f.push(me);
            addNews(theirs, "friends", me, ctx.me());
            addNews(mine, "friends", id, mine.names[id] || "");
            ctx.theirs = true;
            return { did: "friends" };
        }
        if (mine.f.length + mine.o.length >= FRIENDS_MOST || theirs.f.length + theirs.i.length >= FRIENDS_MOST) return { refused: "full" };
        mine.o.push(id); theirs.i.push(me);
        addNews(theirs, "asked", me, ctx.me());
        ctx.theirs = true;
        return { did: "asked" };
    });
};

handlers.FriendAnswer = function (args, context) {
    var yes = args && args.yes === true;
    return friendAction("FriendAnswer", args, function (me, id, mine, theirs, ctx) {
        if (!has(mine.i, id)) return { refused: "not-asked" };
        if (!yes) {
            dropFrom(mine.i, id); dropFrom(theirs.o, me);
            ctx.theirs = true;
            return { did: "declined" };
        }
        if (mine.f.length >= FRIENDS_MOST || theirs.f.length >= FRIENDS_MOST) return { refused: "full" };
        unfriend(me, id, mine, theirs);
        mine.f.push(id); theirs.f.push(me);
        addNews(theirs, "friends", me, ctx.me());
        addNews(mine, "friends", id, mine.names[id] || "");
        ctx.theirs = true;
        return { did: "friends" };
    });
};

handlers.FriendCancel = function (args, context) {
    return friendAction("FriendCancel", args, function (me, id, mine, theirs, ctx) {
        if (!has(mine.o, id)) return { refused: "not-asked" };
        dropFrom(mine.o, id); dropFrom(theirs.i, me);
        ctx.theirs = true;
        return { did: "cancelled" };
    });
};

handlers.FriendRemove = function (args, context) {
    return friendAction("FriendRemove", args, function (me, id, mine, theirs, ctx) {
        if (!has(mine.f, id)) return { refused: "not-friends" };
        unfriend(me, id, mine, theirs);
        addNews(theirs, "unadded", me, ctx.me());
        addNews(mine, "youunadded", id, mine.names[id] || "");
        ctx.theirs = true;
        return { did: "removed" };
    });
};

handlers.FriendBlock = function (args, context) {
    return friendAction("FriendBlock", args, function (me, id, mine, theirs, ctx) {
        if (id === me) return { refused: "cant" };
        if (has(mine.b, id)) return { refused: "already" };
        if (mine.b.length >= FRIENDS_MOST) return { refused: "full" };
        unfriend(me, id, mine, theirs);
        mine.b.push(id);
        addNews(theirs, "blockedyou", me, ctx.me());
        addNews(mine, "youblocked", id, mine.names[id] || "");
        ctx.theirs = true;
        return { did: "blocked" };
    });
};

handlers.FriendUnblock = function (args, context) {
    return friendAction("FriendUnblock", args, function (me, id, mine, theirs, ctx) {
        if (!has(mine.b, id)) return { refused: "not-blocked" };
        dropFrom(mine.b, id);
        addNews(mine, "youunblocked", id, mine.names[id] || "");
        return { did: "unblocked" };
    });
};

// ---------------------------------------------------------------------------------------------------
// Party (GillaParty). The leader's internal data "Gilla.Party" { lead, m: members (not the leader),
// inv: [{ id, t }], names }; each member's "Gilla.PartyOf" = the leader; each invited player's
// "Gilla.PartyAsks" = [{ id: leader, n: name, t }].
// ---------------------------------------------------------------------------------------------------
var PARTY_KEY = "Gilla.Party";
var PARTY_OF_KEY = "Gilla.PartyOf";
var PARTY_ASKS_KEY = "Gilla.PartyAsks";

function partyMine(me) {
    var d = readInternal(me, [PARTY_KEY, PARTY_OF_KEY, PARTY_ASKS_KEY]);
    var party = valOf(d, PARTY_KEY, null);
    if (party && party.lead !== me) party = null;
    return { party: party, of: String(valOf(d, PARTY_OF_KEY, "") || ""), asks: valOf(d, PARTY_ASKS_KEY, []) || [] };
}

function partyOfLeader(lead) {
    var p = valOf(readInternal(lead, [PARTY_KEY]), PARTY_KEY, null);
    if (!p || p.lead !== lead) return null;
    p.m = p.m || []; p.inv = p.inv || []; p.names = p.names || {};
    return p;
}

function freshInvites(list) {
    var out = [];
    for (var i = 0; list && i < list.length; i++) if (now() - (list[i].t || 0) < PARTY_INVITE_MS) out.push(list[i]);
    return out;
}

function inviteIndex(list, id) {
    for (var i = 0; i < list.length; i++) if (list[i].id === id) return i;
    return -1;
}

// The real room code: a code "carried" into another lobby kind is written with a trailing "-".
function spokenCode(code, kind) {
    code = String(code || "");
    if (code.length && code.charAt(code.length - 1) === "-") return code + (KIND_NAMES[kind] || "REGULAR");
    return code;
}

// PartyState {}: { leader, members: [{ id, name, lead }], invited, asks, at: { on, kind, players, most, code },
// ended, now }.
handlers.PartyState = function (args, context) {
    var me = upper(currentPlayerId);
    try {
        var pm = partyMine(me);
        var reply = { leader: "", members: [], invited: [], asks: [], at: { on: false, kind: 0, players: 0, most: 0, code: "" }, ended: false, now: now() };
        var asks = freshInvites(pm.asks);
        for (var a = 0; a < asks.length; a++) reply.asks.push({ id: asks[a].id, name: asks[a].n || "" });
        var party = null;
        if (pm.party) {
            party = pm.party;
            party.m = party.m || []; party.inv = party.inv || []; party.names = party.names || {};
        } else if (pm.of) {
            var lp = partyOfLeader(pm.of);
            if (lp && has(lp.m, me)) {
                party = lp;
            } else {
                reply.ended = true;
                removeInternal(me, PARTY_OF_KEY);
            }
        }
        if (!party) return reply;
        reply.leader = party.lead;
        reply.members.push({ id: party.lead, name: party.names[party.lead] || "", lead: true });
        for (var i = 0; i < party.m.length; i++) reply.members.push({ id: party.m[i], name: party.names[party.m[i]] || "", lead: false });
        var inv = freshInvites(party.inv);
        for (var k = 0; k < inv.length; k++) reply.invited.push({ id: inv[k].id, name: party.names[inv[k].id] || "" });
        try {
            var u = server.GetUserData({ PlayFabId: party.lead, Keys: ["Presence"] });
            var p = presenceOf((u && u.Data) || {});
            if (p) reply.at = { on: p.on, kind: p.kind, players: p.players, most: p.most, code: spokenCode(p.code, p.kind) };
        } catch (e) { }
        return reply;
    } catch (e) {
        log.error("PartyState: " + said(e));
        return { refused: "server" };
    }
};

function partyCall(name, body) {
    try {
        return body(upper(currentPlayerId)) || {};
    } catch (e) {
        if (e && e.refused) return { refused: e.refused };
        log.error(name + ": " + said(e));
        return { refused: "server" };
    }
}

// Out of the party you're in now (a leader's party ends).
function leaveParty(me, pm) {
    if (pm.party) {
        removeInternal(me, PARTY_KEY);
        return "ended";
    }
    if (pm.of) {
        var lp = partyOfLeader(pm.of);
        removeInternal(me, PARTY_OF_KEY);
        if (lp && has(lp.m, me)) {
            dropFrom(lp.m, me);
            writeInternal(pm.of, PARTY_KEY, lp);
            return "left";
        }
    }
    return "";
}

// PartyInvite { id }: a friend asked into your party (one is made with you leading if you have none).
handlers.PartyInvite = function (args, context) {
    args = args || {};
    return partyCall("PartyInvite", function (me) {
        var id = upper(String(args.id || ""));
        if (!isId(id)) return { refused: "bad-player" };
        if (id === me) return { refused: "cant" };
        var fr = friendsOf(me);
        if (has(fr.b, id)) return { refused: "you-blocked" };
        if (!has(fr.f, id)) return { refused: "not-friends" };
        var pm = partyMine(me);
        if (!pm.party && pm.of) {
            var lp = partyOfLeader(pm.of);
            if (lp && has(lp.m, me)) return { refused: "not-leader" };
        }
        var party = pm.party || { lead: me, m: [], inv: [], names: {} };
        party.m = party.m || []; party.inv = freshInvites(party.inv); party.names = party.names || {};
        if (has(party.m, id)) return { refused: "in-party" };
        var myName = nameOf(me);
        var at = inviteIndex(party.inv, id);
        if (at >= 0) party.inv[at].t = now();
        else {
            if (1 + party.m.length + party.inv.length >= PARTY_MOST) return { refused: "full" };
            party.inv.push({ id: id, t: now() });
        }
        party.names[me] = myName || party.names[me] || "";
        party.names[id] = fr.names[id] || party.names[id] || nameOf(id);
        writeInternal(me, PARTY_KEY, party);
        var theirs;
        try {
            theirs = readInternal(id, [PARTY_ASKS_KEY, FRIENDS_KEY]);
        } catch (e) {
            return { refused: "no-such-player" };
        }
        var asks = freshInvites(valOf(theirs, PARTY_ASKS_KEY, []));
        var j = inviteIndex(asks, me);
        if (j >= 0) asks.splice(j, 1);
        asks.push({ id: me, n: party.names[me], t: now() });
        var tf = fill(valOf(theirs, FRIENDS_KEY, {}) || {}, friendsBlank());
        addNews(tf, "partyasked", me, party.names[me]);
        var d = {};
        d[PARTY_ASKS_KEY] = JSON.stringify(asks);
        d[FRIENDS_KEY] = JSON.stringify(tf);
        server.UpdateUserInternalData({ PlayFabId: id, Data: d });
        return { did: "invited", name: party.names[id] };
    });
};

// PartyAnswer { id: the leader, yes }: say yes (join) or no to a party invite.
handlers.PartyAnswer = function (args, context) {
    args = args || {};
    return partyCall("PartyAnswer", function (me) {
        var lead = upper(String(args.id || ""));
        if (!isId(lead)) return { refused: "bad-player" };
        var pm = partyMine(me);
        var asks = freshInvites(pm.asks);
        var i = inviteIndex(asks, lead);
        if (i < 0) return { refused: "not-asked" };
        var ask = asks[i];
        asks.splice(i, 1);
        writeInternal(me, PARTY_ASKS_KEY, asks);
        if (args.yes !== true) return { did: "declined", name: ask.n || "" };
        var lp = partyOfLeader(lead);
        if (!lp) return { refused: "gone" };
        lp.inv = freshInvites(lp.inv);
        var k = inviteIndex(lp.inv, me);
        if (k < 0) return { refused: "gone" };
        if (1 + lp.m.length >= PARTY_MOST) return { refused: "full" };
        if (pm.of !== lead || pm.party) leaveParty(me, pm);
        lp.inv.splice(k, 1);
        addTo(lp.m, me);
        lp.names[me] = nameOf(me) || lp.names[me] || "";
        writeInternal(lead, PARTY_KEY, lp);
        writeInternal(me, PARTY_OF_KEY, lead);
        return { did: "joined", name: lp.names[lead] || ask.n || "" };
    });
};

// PartyLeave {}: out of your party (the leader leaving ends it).
handlers.PartyLeave = function (args, context) {
    return partyCall("PartyLeave", function (me) {
        var did = leaveParty(me, partyMine(me));
        return did ? { did: did, name: "" } : { refused: "not-in-party" };
    });
};

// PartyKick { id }: the leader lets a member go, or takes back an invite.
handlers.PartyKick = function (args, context) {
    args = args || {};
    return partyCall("PartyKick", function (me) {
        var id = upper(String(args.id || ""));
        if (!isId(id)) return { refused: "bad-player" };
        if (id === me) return { refused: "cant" };
        var pm = partyMine(me);
        if (!pm.party) return { refused: pm.of ? "not-leader" : "not-in-party" };
        var party = pm.party;
        party.m = party.m || []; party.inv = party.inv || []; party.names = party.names || {};
        var name = party.names[id] || "";
        if (has(party.m, id)) {
            dropFrom(party.m, id);
            writeInternal(me, PARTY_KEY, party);
            return { did: "kicked", name: name };
        }
        var k = inviteIndex(party.inv, id);
        if (k < 0) return { refused: "not-in-party" };
        party.inv.splice(k, 1);
        writeInternal(me, PARTY_KEY, party);
        try {
            var asks = valOf(readInternal(id, [PARTY_ASKS_KEY]), PARTY_ASKS_KEY, []) || [];
            var j = inviteIndex(asks, me);
            if (j >= 0) { asks.splice(j, 1); writeInternal(id, PARTY_ASKS_KEY, asks); }
        } catch (e) { }
        return { did: "kicked", name: name };
    });
};
