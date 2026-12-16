// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaCloud's members; no method bodies survived).
//  - Bans as the account has them (Ban / Unban, BanUntil, BanForever, BanWhy): out of the room, kept out.
//    Only PlayFab's own AccountBanned (or a moderator's word through ModAct's server) sets them.
//  - Bolts the server didn't pay ("owed": Unpaid, Owe, OweNow...): earned in play, refused by the
//    server's daily cap, asked for again when it's due; bolts spent before what was earned was saved
//    are netted out of what's still to be saved (SpentWhileSaving, TakeBack). All of it is the old
//    server queue's: with GillaEconomy on (PlayFab currencies) nothing is queued, so none of it runs and
//    nothing is ever paid out here.
//  - Run: any CloudScript function, answering with its result as JSON (friends' and the bot's reports,
//    polls, moderators' actions...). ModAct: a moderator's action (the server checks who's asking).
//  - Reports of players go to the CloudScript function reportPlayer (PlayFab/CloudScript/gilla_cloudscript.js
//    posts them to the moderators' Discord), queued on the headset till they're through.
// Signing in stays LoginWithCustomID (Attempt): the build's sign-in server and its device checks
// (SignInUrls, AzureUrl, attestation) aren't used by this project.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.Json;
using UnityEngine;

public partial class GillaCloud
{
    private const string OwedKey = "Gilla.Cloud.Owed";
    private const string ServerBoltsKey = "Gilla.Cloud.ServerBolts";
    private const string ReportsKey = "Gilla.Cloud.Reports";
    public const string ReportFunction = "reportPlayer";
    private const int MostHeadFails = 3;
    private const int MostServerFails = 5;
    private const int MostReportsWaiting = 20;

    // The sign-in server's ways in, by the build: none in this project (PlayFab directly).
    private static readonly string[] SignInUrls = new string[0];
    private const string AzureUrl = "";

    private string headOp;
    private int headFails;
    private int headServerFails;
    private bool lastFailFromServer;
    private Action<Action<string, string>> askAttest;
    private int owed;
    private long owedDue;
    private string owedTo = "";
    private long serverBolts = -1;
    private int earnAsked;
    private long earnBefore;
    private string photonBound;
    private string photonBinding;
    private bool shiftAuthAfterTerms;
    private float nextTermsLook;
    private string reachKind = "";
    private int reachFails;
    private bool rejoin;
    private DateTime ticketAt;
    private bool stateAsking;
    private readonly List<string> reports = new List<string>();
    private bool reporting;
    private bool reportsMissing;
    private float nextReport;
    private int reportFails;

    public static long BanUntil { get; private set; }
    public static bool BanForever { get; private set; }
    public static string BanWhy { get; private set; } = "";
    public static string SignInVia { get; private set; } = "";

    public static int OwedBolts
    {
        get { return instance != null ? instance.OwedHere : 0; }
    }

    // Bolts the server has (and so can be spent on XP), not what's still being saved.
    public static int BoltsForXp
    {
        get { return ForXp(Coins.Bolts, OwedBolts, QueuedEarn); }
    }

    // Bolts earned but not saved on the server yet.
    public static int SavingBolts
    {
        get { return QueuedEarn + OwedBolts; }
    }

    private static int QueuedEarn
    {
        get
        {
            if (instance == null) return 0;
            int n = 0;
            for (int i = 0; i < instance.queue.Count; i++)
            {
                string op = instance.queue[i];
                int v;
                if (op.Length > 2 && op[0] == 'E' && int.TryParse(op.Substring(2), out v)) n += v;
            }
            return n;
        }
    }

    public static bool TermsHoldShiftAuth
    {
        get { return instance != null && instance.shiftAuthAfterTerms; }
    }

    // The queue's first op keeps failing: the state's asked for anyway.
    public static bool StateDespiteQueue(int queued, int headFails)
    {
        return queued <= 0 || headFails >= MostHeadFails;
    }

    // An op the server keeps refusing is let go, not tried for ever.
    public static bool LetHeadGo(int serverFails)
    {
        return serverFails >= MostServerFails;
    }

    // How much of an earn of asked the server didn't pay: all of it when refused, else what it says it gave
    // short of asked (or, saying nothing, what its bolts went up by).
    public static int Unpaid(int asked, long before, string refused, int after, int given, int day)
    {
        if (asked <= 0) return 0;
        if (!string.IsNullOrEmpty(refused)) return asked;
        if (given > 0) return Mathf.Clamp(asked - given, 0, asked);
        if (day == 0 || before < 0) return 0;   // no account in the answer: nothing known, nothing owed
        long up = after - before;
        return (int)Math.Max(0L, Math.Min(asked, asked - up));
    }

    // When owed bolts are asked for again: a daily cap the next (UTC) day, else in ten minutes.
    public static long OwedDue(int owedBolts, string refused, DateTime now)
    {
        if (owedBolts <= 0) return 0;
        DateTime utc = now.ToUniversalTime();
        string r = (refused ?? "").ToLowerInvariant();
        DateTime due = r.Contains("daily") || r.Contains("cap") || r.Contains("limit") || r.Contains("today") ? utc.Date.AddDays(1).AddMinutes(1) : utc.AddMinutes(10);
        return new DateTimeOffset(due).ToUnixTimeMilliseconds();
    }

    public static int Wallet(int server, int owed)
    {
        return Mathf.Max(0, server) + Mathf.Max(0, owed);
    }

    public static int ForXp(int bolts, int owed, int queued)
    {
        return Mathf.Max(0, bolts - Mathf.Max(0, owed) - Mathf.Max(0, queued));
    }

    // Takes price out of bolts still to be saved: the earns queued from from on, then the owed. What's
    // left of price is to be spent from the server's bolts.
    public static int TakeBack(int price, ref int owed, List<string> queue, int from)
    {
        int left = Mathf.Max(0, price);
        if (queue != null)
        {
            for (int i = queue.Count - 1; i >= Mathf.Max(0, from) && left > 0; i--)
            {
                string op = queue[i];
                int v;
                if (op.Length < 3 || op[0] != 'E' || !int.TryParse(op.Substring(2), out v)) continue;
                int take = Mathf.Min(v, left);
                left -= take;
                if (v - take > 0) queue[i] = "E:" + (v - take).ToString();
                else queue.RemoveAt(i);
            }
        }
        if (left > 0 && owed > 0)
        {
            int take = Mathf.Min(owed, left);
            owed -= take;
            left -= take;
        }
        return left;
    }

    // Your Photon user id with your account (the build's server tied them together to stop others
    // passing for you): no such server here, so it's only noted.
    public static void BindPhoton(string uid)
    {
        if (instance == null || string.IsNullOrEmpty(uid) || instance.photonBound == uid) return;
        instance.photonBinding = uid;
        instance.photonBound = uid;
        instance.photonBinding = null;
    }

    public static void RetryShiftAuth()
    {
        if (instance == null) return;
        instance.shiftAuthAfterTerms = false;
        instance.BeginShiftAuth();
    }

    // XP bought with bolts. The old account server takes the bolts itself ("X:"); with the PlayFab economy
    // (the bolts already taken from its currency) your XP is saved with your profile (SaveProfile: "Xp").
    public static void BoughtXp(int xp)
    {
        if (xp <= 0) return;
        if (GillaEconomy.Active)
        {
            ProfileChanged();
            return;
        }
        Enqueue("X:" + xp.ToString());
    }

    // A BE THE MONSTER round played to the end (the server counts them).
    public static void PlayedRound()
    {
        Enqueue("H:1");
    }

    // A connection problem's kind, for knowing when it's changed: "dns", "ssl", "timeout", "refused", "server" or "".
    public static string ReachKind(string error)
    {
        if (string.IsNullOrEmpty(error)) return "";
        string e = error.ToLowerInvariant();
        if (e.Contains("resolve") || e.Contains("dns") || e.Contains("unknown host")) return "dns";
        if (e.Contains("ssl") || e.Contains("certificate") || e.Contains("tls")) return "ssl";
        if (e.Contains("timeout") || e.Contains("timed out")) return "timeout";
        if (e.Contains("refused") || e.Contains("unreachable") || e.Contains("cannot connect")) return "refused";
        if (e.Contains("500") || e.Contains("502") || e.Contains("503") || e.Contains("504") || e.Contains("serviceunavailable")) return "server";
        return "";
    }

    // The headset's clock is behind the server's by over five minutes (secure connections fail then).
    private static bool ClockBehind()
    {
        if (!GillaModeration.ClockSynced) return false;
        return GillaModeration.ServerNowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > 300000L;
    }

    // The account is banned (till until, ms since 1970; or forever): out of the room, no rooms.
    public static void Ban(long until, bool forever, string why)
    {
        BanUntil = forever ? long.MaxValue : until;
        BanForever = forever;
        BanWhy = why ?? "";
        bool now = forever || GillaModeration.Still(until);
        if (!now)
        {
            Unban();
            return;
        }
        if (!Banned)
        {
            Banned = true;
            Debug.LogWarning("[GillaCloud] this account is banned" + (forever ? " for good" : " till " + DateTimeOffset.FromUnixTimeMilliseconds(until).UtcDateTime.ToString("u", CultureInfo.InvariantCulture)) + (BanWhy.Length > 0 ? ": " + BanWhy : ""));
        }
        LeaveRoom();
    }

    public static void Unban()
    {
        bool was = Banned;
        Banned = false;
        BanUntil = 0;
        BanForever = false;
        BanWhy = "";
        if (was)
        {
            Debug.Log("[GillaCloud] the ban is over");
            if (instance != null) instance.BeginSignIn();
        }
    }

    private static void LeaveRoom()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.Runner != null && boot.Runner.IsRunning)
        {
            boot.Disconnect("BANNED");
        }
    }

    // Whether a sign-in ticket is too old to use (or was turned down).
    public static bool TicketStale(DateTime began, DateTime now, bool turnedDown)
    {
        return turnedDown || (now - began).TotalMinutes > 50.0;
    }

    private static IEnumerator FreshTicketForShiftAuth(bool turnedDown)
    {
        if (!NetworkBootstrap.ShiftAuthNeeded) yield break;   // no auth server for this project
        float until = Time.unscaledTime + 20f;
        bool done = false;
        yield return ShiftAuth.RefreshPhotonTicket((ok, fresh) => done = true);
        while (!done && Time.unscaledTime < until) yield return null;
    }

    private bool HeadStuck
    {
        get { return queue.Count > 0 && headFails >= MostHeadFails; }
    }

    // The server didn't pay n of what was earned: owed, asked for again when it's due.
    private void Owe(int n, string refused)
    {
        if (n <= 0) return;
        owed += n;
        owedTo = NetworkBootstrap.PlayerId;
        owedDue = OwedDue(owed, refused, DateTime.UtcNow);
        SaveOwed();
        Debug.Log(string.Format("[GillaCloud] the server didn't pay {0} bolts ({1}): {2} owed, asked for again later", n, string.IsNullOrEmpty(refused) ? "capped" : refused, owed));
    }

    // Bolts spent while some earned aren't saved yet: netted out of those.
    private void SpentWhileSaving(int price)
    {
        int left = TakeBack(price, ref owed, queue, sendingCount);
        SaveQueue();
        SaveOwed();
        if (left > 0)
        {
            Debug.Log("[GillaCloud] " + left + " of a spend of " + price + " bolts is the server's to take");
        }
    }

    private static int BoltShopPrice(string name)
    {
        foreach (GillaBoltShop.Item item in GillaBoltShop.Known)
        {
            if (item != null && item.name == name) return item.price;
        }
        return 0;
    }

    // Owed bolts due: asked for again.
    private void OweNow()
    {
        if (owed <= 0 || owedTo != NetworkBootstrap.PlayerId) return;
        if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < owedDue) return;
        int n = owed;
        owed = 0;
        owedDue = 0;
        SaveOwed();
        Enqueue("E:" + n.ToString());
    }

    private void SaveOwed()
    {
        PlayerPrefs.SetString(OwedKey, owed > 0 ? string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}", owedTo, owed, owedDue) : "");
        PlayerPrefs.SetString(ServerBoltsKey, serverBolts >= 0 ? owedTo + "|" + serverBolts.ToString(CultureInfo.InvariantCulture) : "");
        PlayerPrefs.Save();
    }

    private void LoadOwed(string player)
    {
        owed = 0;
        owedDue = 0;
        owedTo = player ?? "";
        serverBolts = -1;
        string[] parts = PlayerPrefs.GetString(OwedKey, "").Split('|');
        int n;
        long due;
        if (parts.Length == 3 && parts[0] == player && int.TryParse(parts[1], out n) && long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out due))
        {
            owed = Mathf.Max(0, n);
            owedDue = due;
        }
        string[] sb = PlayerPrefs.GetString(ServerBoltsKey, "").Split('|');
        long b;
        if (sb.Length == 2 && sb[0] == player && long.TryParse(sb[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
        {
            serverBolts = b;
        }
    }

    private int OwedHere
    {
        get { return owedTo == NetworkBootstrap.PlayerId ? owed : 0; }
    }

    // A reply from the server: a ban, what an earn came to, then the account.
    private void Heard(Reply reply)
    {
        if (reply == null) return;
        if (reply.banForever || reply.banUntil > 0)
        {
            Ban(reply.banUntil, reply.banForever, reply.banReason);
        }
        if (earnAsked > 0)
        {
            int unpaid = Unpaid(earnAsked, earnBefore, reply.refused, reply.bolts, reply.given, reply.day);
            earnAsked = 0;
            Owe(unpaid, reply.refused);
        }
        if (reply.day != 0)
        {
            serverBolts = reply.bolts;
            SaveOwed();
        }
        Adopt(reply);
    }

    // Any CloudScript function; done gets its result as JSON. Missing function: failed(GillaScriptCall.Missing).
    public static void Run(string function, object args, Action<string> done, Action<string> failed)
    {
        if (done == null) done = _ => { };
        if (failed == null) failed = _ => { };
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            failed("not signed in");
            return;
        }
        ExecuteCloudScriptRequest request = new ExecuteCloudScriptRequest();
        request.FunctionName = function;
        request.FunctionParameter = args;
        try
        {
            PlayFabClientAPI.ExecuteCloudScript(request,
                result =>
                {
                    if (result.Error != null)
                    {
                        string message = result.Error.Message ?? "";
                        if (result.Error.Error == "CloudScriptNotFound" || message.Contains("No function named"))
                        {
                            failed(GillaScriptCall.Missing);
                            return;
                        }
                        failed(result.Error.Error + ": " + message);
                        return;
                    }
                    string json = "";
                    if (result.FunctionResult != null)
                    {
                        json = PlayFabSimpleJson.SerializeObject(result.FunctionResult);
                    }
                    done(json);
                },
                error =>
                {
                    if (error.Error == PlayFabErrorCode.CloudScriptNotFound)
                    {
                        failed(GillaScriptCall.Missing);
                        return;
                    }
                    if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) GillaModeration.Hammered();
                    if (error.Error == PlayFabErrorCode.AccountBanned && instance != null && !Banned) instance.BeBanned();
                    failed(error.GenerateErrorReport());
                },
                null, null);
        }
        catch (Exception e)
        {
            failed(e.Message);
        }
    }

    [Serializable]
    private class ModReply
    {
        public string refused;
        public string did;
        public string name;
        public long until;
    }

    // A moderator's action on a player (mute, kick, ban...): the server checks the asker is a moderator.
    public static void ModAct(string player, string action, int minutes, string reason, string room, Action<string> done)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["player"] = player ?? "";
        args["action"] = action ?? "";
        args["minutes"] = minutes;
        args["reason"] = reason ?? "";
        args["room"] = room ?? "";
        Run("ModAct", args,
            json =>
            {
                ModReply r = null;
                try { r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ModReply>(json); } catch (Exception) { }
                if (r == null)
                {
                    if (done != null) done("NO ANSWER");
                    return;
                }
                if (!string.IsNullOrEmpty(r.refused))
                {
                    if (done != null) done(ModRefusal(r.refused));
                    return;
                }
                string who = string.IsNullOrEmpty(r.name) ? "THEM" : r.name.ToUpperInvariant();
                string until = r.until == long.MaxValue || r.until <= 0 ? "" : " FOR " + GillaModeration.Left(r.until - GillaModeration.ServerNowMs);
                if (done != null) done((string.IsNullOrEmpty(r.did) ? action : r.did).ToUpperInvariant() + " " + who + until);
            },
            why =>
            {
                if (done != null) done(ModRefusal(why));
            });
    }

    // The same, answering whether it was done (true, "") or why not (false, what the server said): the
    // moderator menu's (ModMenu.ModSend). Nothing happens without the server's ModAct.
    public static void ModAct(string player, string action, int minutes, string reason, string room, Action<bool, string> done)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["player"] = player ?? "";
        args["action"] = action ?? "";
        args["minutes"] = minutes;
        args["reason"] = reason ?? "";
        args["room"] = room ?? "";
        Run("ModAct", args,
            json =>
            {
                ModReply r = null;
                try { r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ModReply>(json); } catch (Exception) { }
                if (done == null) return;
                if (r == null) done(false, "NO ANSWER");
                else if (!string.IsNullOrEmpty(r.refused)) done(false, ModRefusal(r.refused));
                else done(true, "");
            },
            why =>
            {
                if (done != null) done(false, ModRefusal(why));
            });
    }

    private static string ModRefusal(string why)
    {
        if (why == GillaScriptCall.Missing) return "NO MODERATION ON THIS SERVER";
        string w = (why ?? "").ToLowerInvariant();
        if (w.Contains("not a moderator") || w.Contains("not allowed") || w.Contains("forbidden")) return "YOU'RE NOT A MODERATOR";
        if (w.Contains("not signed in")) return "NOT SIGNED IN";
        if (w.Contains("no such") || w.Contains("not found")) return "NO SUCH PLAYER";
        return "THE SERVER SAID NO";
    }

    // ---- reports (reportPlayer) ----

    [Serializable]
    private class Report
    {
        public string reportedId;
        public string reportedName;
        public string reason;
        public string comment;
        public string room;
        public string reporter;
        public string reporterName;
        public long time;
        // what the reported player's voice was like (GillaVoiceReports' summary; empty: none)
        public string voice;
    }

    [Serializable]
    private class ReportAnswer
    {
        public bool ok;
        public string refused;
    }

    [Serializable]
    private class KeptReports
    {
        public List<string> reports = new List<string>();
    }

    // A player reported: to the moderators (CloudScript reportPlayer), queued till it gets through.
    public static void Reported(string player, string comment)
    {
        // the leaderboard's comment: "REASON | NAME reported by YOU | room ROOM"
        string reason = comment ?? "";
        string name = "";
        string room = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.RoomLabel : "";
        string[] parts = (comment ?? "").Split(new[] { " | " }, StringSplitOptions.None);
        if (parts.Length >= 2)
        {
            reason = parts[0];
            int by = parts[1].IndexOf(" reported by ", StringComparison.Ordinal);
            name = by >= 0 ? parts[1].Substring(0, by) : parts[1];
        }
        if (parts.Length >= 3 && parts[2].StartsWith("room ", StringComparison.Ordinal))
        {
            room = parts[2].Substring(5);
        }
        Reported(player, name, reason, comment, room);
    }

    public static void Reported(string player, string name, string reason, string comment, string room)
    {
        Reported(player, name, reason, comment, room, "");
    }

    // With what was heard of their voice (GillaVoiceReports): sent as the report's own "voice" field.
    public static void Reported(string player, string name, string reason, string comment, string room, string voice)
    {
        if (string.IsNullOrEmpty(player)) return;
        if (string.IsNullOrEmpty(name))
        {
            foreach (NetworkApe a in NetworkApe.All)
            {
                if (a != null && a.AccountId == player)
                {
                    name = a.PlayerName;
                    break;
                }
            }
        }
        Report r = new Report();
        r.reportedId = player;
        r.reportedName = GillaBotReport.Clean(name, 40);
        r.reason = GillaBotReport.Clean(reason, 60);
        r.comment = GillaBotReport.Clean(comment, 300);
        r.room = GillaBotReport.Clean(room, 60);
        r.reporter = NetworkBootstrap.PlayerId;
        r.reporterName = GillaBotReport.Clean(GillaName.Real, 40);
        r.time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        r.voice = GillaBotReport.Clean(voice, 300);
        if (instance == null)
        {
            Debug.LogWarning("[GillaCloud] no cloud: a report of " + player + " wasn't sent");
            return;
        }
        instance.LoadReports();
        if (instance.reports.Count >= MostReportsWaiting) instance.reports.RemoveAt(0);
        instance.reports.Add(JsonUtility.ToJson(r));
        instance.SaveReports();
        instance.nextReport = Mathf.Min(instance.nextReport, Time.unscaledTime);
    }

    private bool reportsLoaded;

    private void LoadReports()
    {
        if (reportsLoaded) return;
        reportsLoaded = true;
        string json = PlayerPrefs.GetString(ReportsKey, "");
        if (json.Length == 0) return;
        try
        {
            KeptReports kept = JsonUtility.FromJson<KeptReports>(json);
            if (kept != null && kept.reports != null) reports.AddRange(kept.reports.Where(s => !string.IsNullOrEmpty(s)));
        }
        catch (Exception)
        {
        }
    }

    private void SaveReports()
    {
        KeptReports kept = new KeptReports();
        kept.reports = reports;
        PlayerPrefs.SetString(ReportsKey, reports.Count > 0 ? JsonUtility.ToJson(kept) : "");
        PlayerPrefs.Save();
    }

    // Each frame (Update): the next report, when there's one and it's time; owed bolts when due.
    private void Reports()
    {
        LoadReports();
        if (reporting || reports.Count == 0 || reportsMissing || Time.unscaledTime < nextReport) return;
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn()) return;
        string json = reports[0];
        Report r = null;
        try { r = JsonUtility.FromJson<Report>(json); } catch (Exception) { }
        if (r == null)
        {
            reports.RemoveAt(0);
            SaveReports();
            return;
        }
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["reportedId"] = r.reportedId ?? "";
        args["reportedName"] = r.reportedName ?? "";
        args["reason"] = r.reason ?? "";
        args["comment"] = r.comment ?? "";
        args["room"] = r.room ?? "";
        args["reporter"] = r.reporter ?? "";
        args["reporterName"] = r.reporterName ?? "";
        args["time"] = r.time;
        args["version"] = Application.version;
        args["voice"] = r.voice ?? "";
        reporting = true;
        Run(ReportFunction, args,
            answer =>
            {
                reporting = false;
                reportFails = 0;
                ReportAnswer a = null;
                try { a = string.IsNullOrEmpty(answer) ? null : JsonUtility.FromJson<ReportAnswer>(answer); } catch (Exception) { }
                reports.Remove(json);
                SaveReports();
                ReportsSent = ReportsSent + 1;
                nextReport = Time.unscaledTime + 3f;
                if (a != null && !a.ok && !string.IsNullOrEmpty(a.refused))
                {
                    Debug.Log("[GillaCloud] the server turned a report down: " + a.refused);
                }
                else
                {
                    Debug.Log("[GillaCloud] report of " + r.reportedName + " sent to the moderators");
                }
            },
            why =>
            {
                reporting = false;
                if (why == GillaScriptCall.Missing)
                {
                    reportsMissing = true;
                    Debug.LogWarning("[GillaCloud] the PlayFab CloudScript has no " + ReportFunction + " (upload PlayFab/CloudScript/gilla_cloudscript.js): reports wait on this headset");
                    return;
                }
                reportFails++;
                nextReport = Time.unscaledTime + GillaBackoff.Retry(reportFails, 20f, 900f);
                if (reportFails == 1) Debug.LogWarning("[GillaCloud] a report didn't get through, it'll go again: " + why);
            });
    }
}
