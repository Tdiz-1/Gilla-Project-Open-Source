// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source.
//  - Bans (HoldFrameStripe / SettleBatch): out of the room, kept out, till the ban is over.
//  - Bolts the server couldn't pay (owed): kept, sent again when due (MoveDotTable, FitFog, GroupGrain...).
//  - Bolts spent before those earned were saved: taken from those still saving (GrowDial, RestRipple).
//  - Run (FlushBoundsRipple): any CloudScript function, answering with its result as JSON.
//  - Moderators' actions (QueuePath / FadePhase / StretchSwing): CloudScript ModAction; the server checks who asks.
//  - Reports of players: queued as "R:" ops and sent with PlayFab's ReportPlayer (CenterSlots).
//  - Write limits: PlayFab takes so many writes in a while; ops wait for room (FitSheenStripe...).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.Json;
using UnityEngine;

public partial class GillaCloud
{
    // What a failed CloudScript call says when the server has no such function.
    public const string MissingFunction = "the server has no such function";

    private const string OwedKey = "Gilla.Cloud.Owed";
    private const string ServerBoltsKey = "Gilla.Cloud.ServerBolts";
    private const string ReportsKey = "Gilla.Cloud.Reports";
    public const string ReportFunction = "reportPlayer";
    private const int MostReportsWaiting = 20;

    private int owed;
    private long owedDue;        // DateTime ticks (UTC)
    private string owedTo = "";
    private long serverBolts = -1;
    private string photonBound;
    private string reachKind = "";
    private int reachFails;
    private DateTime ticketAt;
    private readonly List<string> reports = new List<string>();
    private bool reporting;
    private bool reportsMissing;
    private float nextReport;
    private int reportFails;

    // ---- bolts ----

    // OwedBolts.
    public static int IconElbow
    {
        get { return instance != null && instance.owedTo == CornerArm ? Mathf.Max(0, instance.owed) : 0; }
    }

    // BoltsForXp: bolts the server has (so can spend on XP), not those still being saved.
    public static int UpperEcho
    {
        get { return SortIcon(Coins.InnerCurve, IconElbow, LensGroup); }
    }

    // SavingBolts.
    public static int BarEdge
    {
        get { return IconElbow + LensGroup; }
    }

    // QueuedEarn.
    private static int LensGroup
    {
        get
        {
            if (instance == null) return 0;
            int n = 0;
            foreach (string op in instance.queue)
            {
                int v;
                string id;
                if (TintNode(op, out v, out id)) n += v;
            }
            return n;
        }
    }

    // Readable name, kept for project callers
    public static int OwedBolts { get { return IconElbow; } }
    // Readable name, kept for project callers
    public static int BoltsForXp { get { return UpperEcho; } }
    // Readable name, kept for project callers
    public static int SavingBolts { get { return BarEdge; } }

    // OwedHere.
    private int OwedHere
    {
        get { return owedTo == CornerArm ? Mathf.Max(0, owed) : 0; }
    }

    // ForXp.
    public static int SortIcon(int pad, int beat, int ratio)
    {
        return Mathf.Max(0, pad - Mathf.Max(0, beat) - Mathf.Max(0, ratio));
    }

    // Unpaid: how much of an earn the server didn't pay ("pace-limit" / "day-limit": its caps).
    public static int SpaceDepthLayer(int depth, long pace, string step, int weight, int cue, int slot)
    {
        if (depth < 1) return 0;
        if (step != "pace-limit" && step != "day-limit") return 0;
        // RECOVERY: unsure — the build's order of the two ways below is guessed: what the server says it gave,
        // else what its bolts went up by.
        if (cue >= 0) return Mathf.Max(0, depth - Mathf.Min(cue, depth));
        if (pace >= 0 && slot != 0) return (int)Math.Max(0L, depth - Math.Max(0L, weight - pace));
        return depth;
    }

    // OwedDue: when owed bolts are sent again (ticks): a day cap the next UTC day, else in a while.
    public static long TakeElbow(int dot, string frame, DateTime pad)
    {
        DateTime due;
        if (frame == "day-limit")
        {
            due = pad.Date.AddDays(1);
        }
        else
        {
            // RECOVERY: unsure — the build divides the owed bolts by a constant the dump doesn't show; 100 is a guess.
            due = pad.AddMinutes(Math.Max(1.0, Math.Min(Math.Max(0, dot), 2000) / 100.0));
        }
        return due.Ticks;
    }

    // TakeBack: price taken out of bolts still to be saved (earns queued from from on, then the owed).
    public static int RestRipple(int rim, ref int step, List<string> count, int from)
    {
        int left = Mathf.Max(0, rim);
        if (count != null)
        {
            for (int i = count.Count - 1; i >= Mathf.Max(0, from) && left > 0; i--)
            {
                int v;
                string id;
                if (!TintNode(count[i], out v, out id) || id.Length > 0) continue;
                int take = Mathf.Min(v, left);
                left -= take;
                if (v - take > 0) count[i] = "E:" + (v - take).ToString();
                else count.RemoveAt(i);
            }
        }
        if (left > 0 && step > 0)
        {
            int take = Mathf.Min(step, left);
            step -= take;
            left -= take;
        }
        return left;
    }

    // Owe: the server couldn't pay range bolts yet: kept, sent again when due.
    private void MoveDotTable(int range, string index)
    {
        if (range < 1) return;
        owedTo = CornerArm;
        owed = Mathf.Min(1000000, owed + range);
        DateTime now = DateTime.UtcNow;
        owedDue = TakeElbow(owed, index, now);
        StackPlane();
        Debug.Log(string.Format("[GillaCloud] the server couldn't pay {0} of your bolts yet ({1}): {2} kept, sent again at {3:HH:mm:ss} UTC", range, index, owed, new DateTime(owedDue, DateTimeKind.Utc)));
    }

    // SpentWhileSaving: the server hadn't got the bolts for a buy yet: taken from those still saving.
    private void GrowDial(int cue)
    {
        int left = RestRipple(cue, ref owed, queue, sendingCount);
        PushCubeSpark();
        StackPlane();
        Debug.Log(string.Format("[GillaCloud] the server hadn't got the bolts for that yet: {0} of its {1} taken from those still saving ({2} owed)", cue - left, cue, owed));
    }

    // OweNow.
    private void FitFog()
    {
        int n = owed;
        if (n < 1) return;
        owed = 0;
        owedDue = 0;
        StackPlane();
        Debug.Log(string.Format("[GillaCloud] sending again the {0} bolts the server couldn't pay before", n));
        StepChunk("E:" + n.ToString());
    }

    // SaveOwed.
    private void StackPlane()
    {
        PlayerPrefs.SetString(OwedKey, owed > 0 ? owedTo + "|" + owed.ToString() + "|" + owedDue.ToString(CultureInfo.InvariantCulture) : "");
        PlayerPrefs.Save();
    }

    // LoadOwed: the bolts owed to this account (player null: whoever they're owed to, till signed in).
    private void GroupGrain(string edge)
    {
        owed = 0;
        owedDue = 0;
        owedTo = edge ?? "";
        serverBolts = -1;
        string[] parts = PlayerPrefs.GetString(OwedKey, "").Split('|');
        int n;
        long due;
        if (parts.Length == 3 && (edge == null || parts[0] == edge) && int.TryParse(parts[1], out n) && long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out due))
        {
            owedTo = parts[0];
            owed = Mathf.Clamp(n, 0, 1000000);
            owedDue = due;
            if (owed > 0)
            {
                Debug.Log(string.Format("[GillaCloud] {0} bolts the server couldn't pay before are kept for you, sent again as soon as you're signed in", owed));
            }
        }
        string[] sb = PlayerPrefs.GetString(ServerBoltsKey, "").Split('|');
        long b;
        if (sb.Length == 2 && sb[0] == owedTo && long.TryParse(sb[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
        {
            serverBolts = b;
        }
    }

    // Heard: the server's bolts, as last heard (an earn's "before").
    private void Heard(Reply reply)
    {
        if (reply == null || reply.day == 0) return;
        serverBolts = reply.bolts;
        PlayerPrefs.SetString(ServerBoltsKey, CornerArm + "|" + serverBolts.ToString(CultureInfo.InvariantCulture));
    }

    // ---- bans ----

    // Ban: the account is banned (till hint, ms since 1970; or for good).
    public static void HoldFrameStripe(long hint, bool arc, string gap)
    {
        WristGrid = true;
        FadeWeight = arc ? long.MaxValue : hint;
        LeanIndex = arc;
        PadStripe = gap ?? "";
        if (!arc && !GillaModeration.Still(hint))
        {
            SettleBatch();
            return;
        }
        if (instance != null) instance.SwapRing();
        else RestNoiseWrist();
    }

    // Unban.
    public static void SettleBatch()
    {
        bool was = WristGrid;
        WristGrid = false;
        FadeWeight = 0;
        LeanIndex = false;
        PadStripe = "";
        if (!was) return;
        Debug.Log("[GillaCloud] the ban is over");
        if (instance != null)
        {
            instance.rejoin = true;
            instance.TurnSwayFlare();
        }
    }

    // Readable name, kept for project callers
    public static void Ban(long until, bool forever, string why) { HoldFrameStripe(until, forever, why); }
    // Readable name, kept for project callers
    public static void Unban() { SettleBatch(); }

    // LeaveRoom.
    private static void RestNoiseWrist()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.Runner != null && boot.Runner.IsRunning)
        {
            boot.Disconnect("BANNED");
        }
    }

    // ---- connection ----

    // ReachKind: a connection problem's kind.
    public static string SettleMeterSwing(string size)
    {
        if (size == null) return "unknown";
        string e = size.Trim().ToLowerInvariant();
        if (e.Contains("resolve")) return "dns";
        if (e.Contains("ssl") || e.Contains("certificate") || e.Contains("tls")) return "ssl";
        if (e.Contains("timeout") || e.Contains("timed out")) return "timeout";
        if (e.Contains("no internet")) return "offline";
        if (e.Contains("connect")) return "connect";
        return e.Length > 0 ? e : "unknown";
    }

    // Readable name, kept for project callers
    public static string ReachKind(string error) { return SettleMeterSwing(error); }

    // The headset's clock is behind the server's by over five minutes (secure connections fail then).
    private static bool ClockBehind()
    {
        if (!GillaModeration.ClockSynced) return false;
        return GillaModeration.ServerNowMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > 300000L;
    }

    // ClampGrid (TicketStale): a session ticket 8 hours old (or turned down) is stale.
    public static bool RaiseRatio(DateTime frame, DateTime span, bool pace)
    {
        return pace || (span - frame).TotalHours >= 8.0;
    }

    // BindPhoton: your Photon user id put on your account (CloudScript BindPhoton). It gates nothing.
    public static void CollectDrift(string cell)
    {
        if (instance == null || !BeatStyle || string.IsNullOrEmpty(cell) || cell.Length > 64) return;
        if (cell == instance.photonBound) return;
        instance.photonBound = cell;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["u"] = cell;
        FlushBoundsRipple("BindPhoton", args,
            json =>
            {
                if (json == null || !json.Contains("\"ok\""))
                {
                    Debug.LogWarning("[GillaCloud] the server didn't take your Photon id: " + json);
                }
            },
            why =>
            {
                if (instance != null) instance.photonBound = null;
                Debug.LogWarning("[GillaCloud] couldn't put your Photon id on your account: " + why);
            });
    }

    // Readable name, kept for project callers
    public static void BindPhoton(string uid) { CollectDrift(uid); }

    // ---- retries ----

    // StateBusyRetry.
    public static float PairEdgePlane(int pace)
    {
        return Mathf.Min(20f, 1 << Mathf.Clamp(pace - 1, 0, 5));
    }

    // RetryAfter.
    public static float PlaceExtent(int phase)
    {
        return Mathf.Min(20f, (1 << Mathf.Clamp(phase - 1, 0, 3)) * 3f);
    }

    // RetryBusy.
    public static float PruneFog(int ratio, bool line)
    {
        if (line) return Mathf.Min(2.5f, 0.4f * Mathf.Pow(2f, Mathf.Clamp(ratio - 1, 0, 10)));
        return PlaceExtent(ratio);
    }

    // LetHeadGo: the head's let go after three errors.
    public static bool PoseHalo(int span)
    {
        return span > 2;
    }

    // Busy: PlayFab's "too many" answers.
    public static bool SlideGrainBatch(int edge, PlayFabErrorCode cue)
    {
        return edge == 429 || (int)cue == 1342 || (int)cue == 1199 || (int)cue == 1130;
    }

    // ---- write limits (PlayFab takes so many writes in a while) ----

    // Flying: a call made in the last 6 s still to answer.
    private bool CornerRange
    {
        get
        {
            float now = Time.unscaledTime;
            for (int i = callTimes.Count - 1; i >= 0; i--)
            {
                if (now - callTimes[i] > 6f) callTimes.RemoveAt(i);
            }
            return callTimes.Count > 0 && sendingCount > 0;
        }
    }

    // Hurried: a purchase's waiting and the next send is near.
    private bool CurvePlane
    {
        get { return CueThumb && queue.Count > 0 && nextSend - Time.unscaledTime < 0.6f; }
    }

    // A purchase waits on an answer.
    private bool CueThumb
    {
        get { return purchases.Count > 0; }
    }

    // QueueFirst: the head's the op being tried.
    private bool PalmRing
    {
        get { return queue.Count > 0 && headOp != null && queue[0] == headOp; }
    }

    // WritesOf: which writes an op makes.
    public static Writes GatherStripeChunk(string ratio)
    {
        if (string.IsNullOrEmpty(ratio)) return Writes.None;
        // RECOVERY: unsure — the build looks the op's letter up in a table the dump doesn't show; reports write
        // nothing, buys and the stash write the inventory too, everything else the account's data.
        switch (ratio[0])
        {
            case 'R': return Writes.None;
            case 'B':
            case 'U':
            case 'S':
            case 'T':
            case 'P':
            case 'K':
                return Writes.Data | Writes.Inventory;
            default:
                return Writes.Data;
        }
    }

    // WritesWait: how long till there's room for page's writes.
    private float FitSheenStripe(Writes page, float weight)
    {
        float wait = 0f;
        if ((page & Writes.Data) != 0)
        {
            wait = Mathf.Max(0f, Mathf.Max(TrimArc(dataWrites, weight, 16f, 8), TrimArc(dataWrites, weight, 300f, 140)));
        }
        if ((page & Writes.Inventory) != 0)
        {
            wait = Mathf.Max(wait, Mathf.Max(TrimArc(inventoryWrites, weight, 16f, 8), TrimArc(inventoryWrites, weight, 300f, 140)));
        }
        return wait;
    }

    // WriteWait: rows writes at most in tile seconds: how long till the next fits.
    public static float TrimArc(IList<float> size, float phase, float tile, int rows)
    {
        int most = Mathf.Max(1, rows);
        int inWindow = 0;
        for (int i = 0; i < size.Count; i++)
        {
            if (phase - size[i] < tile) inWindow++;
        }
        if (inWindow < most) return 0f;
        float oldest = size[size.Count - most];
        return Mathf.Max(0f, oldest + tile - phase);
    }

    // Wrote.
    private void Wrote(Writes w)
    {
        float now = Time.unscaledTime;
        if ((w & Writes.Data) != 0) MeasureShadow(dataWrites, now);
        if ((w & Writes.Inventory) != 0) MeasureShadow(inventoryWrites, now);
    }

    // KeepWrite: a write now; those over 300 s old (or past the 140 kept) go.
    public static void MeasureShadow(List<float> frame, float range)
    {
        frame.Add(range);
        int drop = 0;
        while (drop < frame.Count && (range - frame[drop] >= 300f || frame.Count - drop > 140)) drop++;
        if (drop > 0) frame.RemoveRange(0, drop);
    }

    // ---- Run ----

    // Run: any CloudScript function; done gets its result as JSON. Waits while the queue's sending.
    public static void FlushBoundsRipple(string rim, Dictionary<string, object> arc, Action<string> offset, Action<string> weight)
    {
        if (offset == null) offset = _ => { };
        if (weight == null) weight = _ => { };
        if (instance == null || !BeatStyle)
        {
            weight("not signed in");
            return;
        }
        if (instance.sendingCount > 0 || instance.stateAsking || instance.running)
        {
            instance.runsWaiting.Enqueue(new ValueTuple<string, Dictionary<string, object>, Action<string>, Action<string>>(rim, arc, offset, weight));
            return;
        }
        instance.StepCell(rim, arc, offset, weight);
    }

    // Readable name, kept for project callers (they pass any args object).
    public static void Run(string function, object args, Action<string> done, Action<string> failed)
    {
        Dictionary<string, object> dict = args as Dictionary<string, object>;
        if (dict != null || args == null)
        {
            FlushBoundsRipple(function, dict, done, failed);
            return;
        }
        if (done == null) done = _ => { };
        if (failed == null) failed = _ => { };
        if (instance == null || !BeatStyle)
        {
            failed("not signed in");
            return;
        }
        instance.StepCellObject(function, args, done, failed);
    }

    // RunNow.
    private void StepCell(string hint, Dictionary<string, object> cell, Action<string> range, Action<string> index)
    {
        StepCellObject(hint, cell, range, index);
    }

    private void StepCellObject(string function, object args, Action<string> done, Action<string> failed)
    {
        if (!PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            failed("not signed in");
            return;
        }
        running = true;
        callTimes.Add(Time.unscaledTime);
        ExecuteCloudScriptRequest request = new ExecuteCloudScriptRequest();
        request.FunctionName = function;
        request.FunctionParameter = args;
        try
        {
            PlayFabClientAPI.ExecuteCloudScript(request,
                result =>
                {
                    running = false;
                    if (result.Error != null)
                    {
                        string message = result.Error.Message ?? "";
                        if (result.Error.Error == "CloudScriptNotFound" || message.Contains("No function named"))
                        {
                            failed(MissingFunction);
                            return;
                        }
                        failed(result.Error.Error + ": " + message);
                        return;
                    }
                    done(result.FunctionResult != null ? PlayFabSimpleJson.SerializeObject(result.FunctionResult) : "");
                },
                error =>
                {
                    running = false;
                    if (error.Error == PlayFabErrorCode.CloudScriptNotFound)
                    {
                        failed(MissingFunction);
                        return;
                    }
                    if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) GillaModeration.Hammered();
                    if (error.Error == (PlayFabErrorCode)1074) ResizeGrain();
                    else if (error.Error == PlayFabErrorCode.AccountBanned && !WristGrid) SwapRing();
                    failed(error.GenerateErrorReport());
                },
                null, null);
        }
        catch (Exception e)
        {
            running = false;
            failed(e.Message);
        }
    }

    // ---- moderators ----

    [Serializable]
    private class ModReply
    {
        public string refused;
        public string did;
        public string name;
        public long until;
    }

    // ModAct: a moderator's action on a player (CloudScript ModAction; the server checks the asker):
    // cell(done, what's shown, the player's name).
    public static void QueuePath(string step, string slot, int tile, string ring, string room, Action<bool, string, string> cell)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["player"] = step ?? "";
        args["action"] = slot ?? "";
        args["minutes"] = tile;
        args["reason"] = ring ?? "";
        args["room"] = room ?? "";
        FlushBoundsRipple("ModAction", args,
            json =>
            {
                ModReply r = null;
                try { r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ModReply>(json); } catch (Exception) { }
                if (cell == null) return;
                if (r == null) cell(false, "THE SERVER SAID NO", "");
                else if (!string.IsNullOrEmpty(r.refused)) cell(false, FitGripHandle(r.refused), r.name ?? "");
                else
                {
                    cell(true, (string.IsNullOrEmpty(r.did) ? slot : r.did).ToUpperInvariant(), r.name ?? "");
                }
            },
            why =>
            {
                if (cell != null) cell(false, FitGripHandle(why), "");
            });
    }

    // ModAct, answering whether it was done and why not.
    public static void FadePhase(string rim, string cue, int cell, string hint, string rows, Action<bool, string> done)
    {
        QueuePath(rim, cue, cell, hint, rows, (ok, said, name) =>
        {
            if (done != null) done(ok, ok ? "" : said);
        });
    }

    // Readable name, kept for project callers
    public static void ModAct(string player, string action, int minutes, string reason, string room, Action<bool, string> done)
    {
        FadePhase(player, action, minutes, reason, room, done);
    }

    // Readable name, kept for project callers
    public static void ModAct(string player, string action, int minutes, string reason, string room, Action<bool, string, string> done)
    {
        QueuePath(player, action, minutes, reason, room, done);
    }

    // RECOVERY: kept for project callers (not in build): the answer as one line ("KICK NAME").
    public static void ModAct(string player, string action, int minutes, string reason, string room, Action<string> done)
    {
        QueuePath(player, action, minutes, reason, room, (ok, said, name) =>
        {
            if (done == null) return;
            done(ok ? said + " " + (string.IsNullOrEmpty(name) ? "THEM" : name.ToUpperInvariant()) : said);
        });
    }

    // ModCloseCode: a room code closed for a while (CloudScript ModAction "closecode").
    public static void StretchSwing(string index, int layer, string count, Action<bool, string> span)
    {
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["action"] = "closecode";
        args["code"] = index ?? "";
        args["minutes"] = layer;
        args["reason"] = count ?? "";
        FlushBoundsRipple("ModAction", args,
            json =>
            {
                ModReply r = null;
                try { r = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<ModReply>(json); } catch (Exception) { }
                if (span == null) return;
                if (r == null) span(false, "THE SERVER SAID NO");
                else if (!string.IsNullOrEmpty(r.refused)) span(false, FitGripHandle(r.refused));
                else span(true, "");
            },
            why =>
            {
                if (span != null) span(false, FitGripHandle(why));
            });
    }

    // Readable name, kept for project callers
    public static void ModCloseCode(string code, int minutes, string reason, Action<bool, string> done)
    {
        StretchSwing(code, minutes, reason, done);
    }

    // ModRefusal: the server's word for a refused mod action, as shown.
    private static string FitGripHandle(string count)
    {
        if (count == MissingFunction) return "THE SERVER HASN'T GOT THIS YET";
        switch (count)
        {
            case "not-a-moderator": return "YOU'RE NOT A MODERATOR";
            case "a-moderator": return "NOT ON A MODERATOR";
            case "yourself": return "NOT ON YOURSELF";
            case "no-such-player": return "NO ACCOUNT FOR THEM";
            case "bad-player": return "NO ACCOUNT FOR THEM";
            case "bad-length": return "THAT TIME ISN'T ALLOWED";
            case "no-reason": return "PICK A REASON";
            case "bad-room": return "THE SERVER HASN'T GOT THIS YET";
            case "bad-action": return "THE SERVER HASN'T GOT THIS YET";
            case "not-an-owner": return "OWNERS ONLY";
            case "an-owner": return "NOT ON AN OWNER";
            case "bad-code": return "THAT ISN'T A CODE";
            case "too-many-codes": return "TOO MANY CODES CLOSED";
            case "too-many": return "TOO MANY THIS HOUR";
            case "too-fast": return "TOO FAST, TRY AGAIN";
            case "not-signed-in": return "NOT SIGNED IN";
        }
        if (count == "not signed in" || count == "not logged in") return "NOT SIGNED IN";
        return "REFUSED: " + (count ?? "").ToUpperInvariant();
    }

    // ---- reports ----

    // SendReport: an "R:player:comment" op, through PlayFab's ReportPlayer.
    private void CenterSlots(string cue)
    {
        string[] parts = cue.Split(':');
        string comment = "";
        try
        {
            comment = parts.Length > 2 ? Encoding.UTF8.GetString(Convert.FromBase64String(parts[2])) : "";
        }
        catch (FormatException)
        {
        }
        sendingCount = 1;
        ReportPlayerClientRequest request = new ReportPlayerClientRequest();
        request.ReporteeId = parts.Length > 1 ? parts[1] : "";
        request.Comment = comment;
        PlayFabClientAPI.ReportPlayer(request, ReportSent, ReportFailed, null, null);
    }

    // <CenterSlots>b__232_0.
    private void ReportSent(ReportPlayerClientResult index)
    {
        if (queue.Count > 0) queue.RemoveAt(0);
        sendingCount = 0;
        PushCubeSpark();
        PivotOrder = PivotOrder + 1;
        nextSend = Time.unscaledTime + 0.25f;
        Debug.Log(string.Format("[GillaCloud] report sent, {0} left today", index.SubmissionsRemaining));
    }

    // <CenterSlots>b__232_1.
    private void ReportFailed(PlayFabError offset)
    {
        sendingCount = 0;
        nextSend = Time.unscaledTime + 20f;
        PlayFabErrorCode code = offset.Error;
        if (code == (PlayFabErrorCode)1074)
        {
            ResizeGrain();
            return;
        }
        if (offset.HttpCode > 499 || code == (PlayFabErrorCode)1123 || code == (PlayFabErrorCode)2)
        {
            Debug.LogWarning("[GillaCloud] a report didn't get through, it'll go again: " + offset.GenerateErrorReport());
            return;
        }
        Debug.LogWarning("[GillaCloud] PlayFab refused a report, dropped: " + offset.GenerateErrorReport());
        if (queue.Count > 0) queue.RemoveAt(0);
        PushCubeSpark();
    }

    // RECOVERY: kept for project callers (not in build): the project's fuller report to the moderators
    // (CloudScript reportPlayer, with name, reason, room and what the voice was like), on top of the build's
    // PlayFab ReportPlayer.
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

    // RECOVERY: kept for project callers (not in build)
    public static void Reported(string player, string name, string reason, string comment, string room)
    {
        Reported(player, name, reason, comment, room, "");
    }

    // RECOVERY: kept for project callers (not in build)
    public static void Reported(string player, string name, string reason, string comment, string room, string voice)
    {
        if (string.IsNullOrEmpty(player)) return;
        LiftBlur(player, string.IsNullOrEmpty(comment) ? reason : comment);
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
        r.reportedName = Clean(name, 40);
        r.reason = Clean(reason, 60);
        r.comment = Clean(comment, 300);
        r.room = Clean(room, 60);
        r.reporter = NetworkBootstrap.PlayerId;
        r.reporterName = Clean(GillaName.Real, 40);
        r.time = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        r.voice = Clean(voice, 300);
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

    private void Reports()
    {
        LoadReports();
        if (reporting || reports.Count == 0 || reportsMissing || Time.unscaledTime < nextReport) return;
        if (!PlayFabSettings.staticPlayer.IsClientLoggedIn()) return;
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
        FlushBoundsRipple(ReportFunction, args,
            answer =>
            {
                reporting = false;
                reportFails = 0;
                ReportAnswer a = null;
                try { a = string.IsNullOrEmpty(answer) ? null : JsonUtility.FromJson<ReportAnswer>(answer); } catch (Exception) { }
                reports.Remove(json);
                SaveReports();
                nextReport = Time.unscaledTime + 3f;
                if (a != null && !a.ok && !string.IsNullOrEmpty(a.refused))
                {
                    Debug.Log("[GillaCloud] the server turned a report down: " + a.refused);
                }
            },
            why =>
            {
                reporting = false;
                if (why == MissingFunction)
                {
                    reportsMissing = true;
                    return;
                }
                reportFails++;
                nextReport = Time.unscaledTime + GillaBackoff.Retry(reportFails, 20f, 900f);
            });
    }

    // A line made safe to keep: whitespace and control characters as single spaces, at most most characters.
    private static string Clean(string s, int most)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder sb = new StringBuilder(Math.Min(s.Length, most));
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                if (sb.Length > 0 && sb[sb.Length - 1] != ' ')
                {
                    if (sb.Length >= most) break;
                    sb.Append(' ');
                }
                continue;
            }
            if (sb.Length >= most) break;
            sb.Append(c);
        }
        return sb.ToString();
    }
}
