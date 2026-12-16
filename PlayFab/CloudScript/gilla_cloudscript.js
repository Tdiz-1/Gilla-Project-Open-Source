// ORIGINAL PROJECT ATTRIBUTION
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
    s = s.replace(/@(everyone|here)/gi, "@​$1");     // no mass pings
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
// Anyone who isn't staff and uses a staff function (or whose game says it has a staff menu switched on)
// is banned for NOT_STAFF_BAN_HOURS.
//
// >>>>> PUT YOUR STAFF HERE (several IDs per role: ["ID1", "ID2"]) <<<<<
var STAFF = {
    owner: ["YOUR_PLAYFAB_ID"],
    dev: [],
    admin: [],
    moderator: []
};
// More without uploading a new revision: Game Manager > Content > Title Data > Internal Data, key
// "GillaStaff", value JSON like {"admin":["0123456789ABCDEF"],"moderator":["FEDCBA9876543210"]}
// (added to the lists above). Owners can also give and take the dev role in game: the owner menu's
// GRANT page, OWNER toggle.
var STAFF_KEY = "GillaStaff";
var NOT_STAFF_BAN_HOURS = 168;   // 7 days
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

function banNotStaff(why) {
    try {
        server.BanUsers({ Bans: [{
            PlayFabId: currentPlayerId,
            DurationInHours: NOT_STAFF_BAN_HOURS,
            Reason: "Used a staff menu without being staff (" + clean(why, 60) + ")"
        }] });
    } catch (e) {
        log.error("banning " + currentPlayerId + ": " + e);
    }
    if (webhookSet(DISCORD_WEBHOOK_URL)) {
        postToDiscord(DISCORD_WEBHOOK_URL, {
            username: "Gilla Staff Guard",
            allowed_mentions: { parse: [] },
            content: "Banned `" + currentPlayerId + "` for " + NOT_STAFF_BAN_HOURS + " hours: used a staff menu without being staff (" + clean(why, 60) + ")"
        });
    }
    return { refused: "not staff: banned for 7 days" };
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
    if ((args.ownerMenu === true && !r.ownerMenu) || (args.staffMenu === true && !r.staffMenu)) {
        var refused = banNotStaff("had it switched on");
        refused.roles = [];
        return refused;
    }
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
    if (!me.ownerMenu) return banNotStaff("admin " + (action || "call"));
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
    if (!me.staffMenu) return banNotStaff("staff " + (action || "call"));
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
var POLL_URL = "https://pastebin.com/raw/5kjiCh5U";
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
