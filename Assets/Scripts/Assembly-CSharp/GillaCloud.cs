// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL), not the original source. The build is obfuscated:
// the real bodies carry the build names used here; the readable names other project files call are thin wrappers.
// OPEN SOURCE: signs in to PlayFab with a device custom id only (any title id: set yours in PlayFabSharedSettings).
// No Meta user, proof or attestation, and no sign-in server. With no title id, or offline, the game plays on
// with offline coins.
//
// The account's queue: every change to coins, bolts, XP, purchases, quests, hunts, the stash and the advent
// calendar is queued here ("E:", "S:", "B:"...), kept on the headset (PlayerPrefs "Gilla.Cloud.Queue") and sent
// one at a time to the server's CloudScript (Earn, SpendBolts, Buy...). The answer is the account as the server
// has it (Reply), taken in by SlideIndex once nothing is waiting.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.SharedModels;

public partial class GillaCloud : MonoBehaviour
{
    [Serializable]
    public class Reply
    {
        public string ticket;
        public string player;
        public string refused;
        public string banReason;
        public string entityToken;
        public string entityId;
        public string entityType;
        public string entityTokenExpires;
        public string lastLogin;
        public string displayName;
        public string created;
        public bool isNew;
        public bool attested;
        public long banUntil;
        public bool banForever;
        public int coins;
        public int bolts;
        public int xp;
        public int day;
        public int dailyGiven;
        public long nextDaily;
        public string[] owned;
        public int[] claimed;
        public int given;
        public int serial;
        public int advent = -1;
        public int streak = -1;
        public int streakBest;
        public int streakLost;
        public int streakBuys;
        public int boughtStreak;
        public long streakBackLeft;
        public string streakBackSku;
        public string streakBackUsd;
        public string streakRefused;
        public int vouched;
        public int vouchesBad;
        public int puts;
        // RECOVERY: not in the build's Reply; kept for the project's staff menus (AskAdmin / Admin answers).
        public bool banned;
        public bool admin;
        public bool staff;
        public bool root;
        public string[] roles;
    }

    // Which writes an op makes (PlayFab limits how many it takes in a while).
    [Flags]
    public enum Writes
    {
        None = 0,
        Data = 1,
        Inventory = 2
    }

    public static string TitleId { get { return PlayFabSettings.staticSettings.TitleId; } }
    private const string QueueKey = "Gilla.Cloud.Queue";
    private const string ProfileKey = "Gilla.Cloud.ProfileUnsaved";
    private const float ProfileEvery = 5f;
    private const float StateEvery = 1800f;

    private static GillaCloud instance;

    // ---- instance state (the build's field names are obfuscated; these are readable ones) ----
    private readonly List<string> queue = new List<string>();
    private int sendingCount;
    private int purchaseSerial;
    private readonly Dictionary<string, ValueTuple<int, Action<string, int>>> purchases = new Dictionary<string, ValueTuple<int, Action<string, int>>>();
    private readonly Queue<ValueTuple<string, Dictionary<string, object>, Action<string>, Action<string>>> runsWaiting = new Queue<ValueTuple<string, Dictionary<string, object>, Action<string>, Action<string>>>();
    private readonly List<float> callTimes = new List<float>();
    private readonly List<float> dataWrites = new List<float>();
    private readonly List<float> inventoryWrites = new List<float>();
    private bool signingIn;
    private bool attempting;
    private bool rejoin;
    private bool profileUnsaved;
    private bool applying;
    private bool stateAsking;
    private bool stateFailed;
    private float stateBusyAt;
    private int stateFails;
    private bool running;
    private float nextSend;
    private float nextProfile;
    private float nextState;
    private string headOp;
    private int headFails;
    private int busyFails;
    private int earnAsked;
    private long earnBefore = -1;

    // ---- static state ----
    public static bool BeatStyle { get; private set; }          // signed in
    public static bool WristGrid { get; private set; }          // banned
    public static long FadeWeight { get; private set; }         // banned till (ms since 1970)
    public static bool LeanIndex { get; private set; }          // banned for good
    public static string PadStripe { get; private set; } = "";  // why banned
    public static int PivotOrder { get; private set; }          // reports sent
    public static string Problem { get; private set; } = "";
    public static string SignInVia { get; private set; } = "";
    public static string CornerArm { get { return NetworkBootstrap.PlayerId ?? ""; } }   // the PlayFab id

    // A redeemed purchase's answer: (sku, refused or "").
    public static event Action<string, string> Redeemed;

    public static bool SignedIn { get { return BeatStyle; } }
    public static bool Banned { get { return WristGrid; } }
    public static long BanUntil { get { return FadeWeight; } }
    public static bool BanForever { get { return LeanIndex; } }
    public static string BanWhy { get { return PadStripe; } }
    public static int ReportsSent { get { return PivotOrder; } }

    // RECOVERY: kept for project callers (not in build): the staff roles the project's own "Publish" answers.
    public static bool AdminConfirmed { get; private set; }
    public static bool StaffConfirmed { get; private set; }
    public static bool RootAdmin { get; private set; }
    private static string publishedFor;

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Forget()
    {
        instance = null;
        BeatStyle = false;
        WristGrid = false;
        FadeWeight = 0;
        LeanIndex = false;
        PadStripe = "";
        Problem = "";
        SignInVia = "";
        PivotOrder = 0;
        Redeemed = null;
        AdminConfirmed = false;
        StaffConfirmed = false;
        RootAdmin = false;
        publishedFor = null;
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)1)]
    private static void Boot()
    {
        // PlayFab signs in in the editor too (coins, cosmetics, bundles), as soon as a Title ID is set.
        if (string.IsNullOrEmpty(PlayFabSettings.staticSettings.TitleId))
        {
            Debug.LogWarning("[GillaCloud] no PlayFab Title ID set (Assets/Resources/PlayFabSharedSettings): staying offline");
        }
        else
        {
            TrackWrist();
        }
        Coins.Infinite = false;
    }

    // Make: the cloud's object, and the queue as this headset kept it.
    private static void TrackWrist()
    {
        GameObject go = new GameObject("GillaCloud");
        UnityEngine.Object.DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaCloud>();
        string[] parts = PlayerPrefs.GetString(QueueKey, "").Split('|');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length >= 3 || parts[i] == "H")
            {
                instance.queue.Add(parts[i]);
            }
        }
        instance.GroupGrain(null);
    }

    // The PlayFab login starts by itself after a moment, in the background; nothing waits on it.
    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        TurnSwayFlare();
    }

    // ---- what's queued (the build's public ops) ----

    public static void TrimSpot(int ring)
    {
        StepChunk("E:" + ring.ToString());
    }

    public static void SeekCubeFog(string count)
    {
        StepChunk("S:" + count);
    }

    public static void GatherDrift(int page)
    {
        StepChunk("X:" + page.ToString());
    }

    public static void SeekWaveMargin(int dot)
    {
        if (dot < 1) return;
        StepChunk("K:" + dot.ToString());
    }

    public static void DimEdge(int step)
    {
        StepChunk("A:" + step.ToString());
    }

    public static void QueuePace(int ring, int cell, int tile)
    {
        StepChunk("G:" + ring.ToString() + ":" + cell.ToString() + ":" + tile.ToString());
    }

    public static void WidenPalmChain(string step)
    {
        StepChunk("U:" + step);
    }

    public static void GrowCube(List<string> size)
    {
        StepChunk("B:" + string.Join(",", size));
    }

    public static void RollShade(int beat, int slot)
    {
        StepChunk("Q:" + beat.ToString() + ":" + slot.ToString());
    }

    public static void QueuePulse(string frame)
    {
        if (instance == null || string.IsNullOrEmpty(frame)) return;
        if (instance.queue.Contains("P:" + frame)) return;
        StepChunk("P:" + frame);
    }

    public static void LiftBlur(string pace, string weight)
    {
        StepChunk("R:" + pace + ":" + Convert.ToBase64String(Encoding.UTF8.GetBytes(weight ?? "")));
    }

    // A round played to the end: won (1/0) and the hunt it was, or no result (-1).
    public static void RestGrain(int step = -1, string rows = null)
    {
        if (step < 0)
        {
            StepChunk("H");
            return;
        }
        if (Clean(rows))
        {
            StepChunk("H:" + step.ToString() + ":" + rows + ":" + PickEdge());
            return;
        }
        StepChunk("H:" + step.ToString());
    }

    // A hunt's result (1 won, 2 void, else lost) with the vouches for it.
    public static void StampEcho(int offset, string phase, string beat)
    {
        if (!Clean(phase) || (beat ?? "").IndexOf(':') >= 0 || (beat ?? "").IndexOf('|') >= 0)
        {
            Debug.Log("[GillaCloud] a win streak claim with ':', '|' in it dropped: " + phase);
            return;
        }
        StepChunk("V:" + offset.ToString() + ":" + phase + ":" + (beat ?? "") + ":" + PickEdge());
    }

    public static void LerpTimer(string cell)
    {
        if (!Clean(cell)) return;
        StepChunk("W:" + cell);
    }

    // A bolt-shop buy: the price is taken here now and given back if the server refuses it.
    public static bool WrapElbow(string page, int tile, Action<string, int> pace)
    {
        if (instance == null || !BeatStyle || !Clean(page)) return false;
        int price = Mathf.Max(0, tile);
        instance.purchaseSerial++;
        string op = "S:" + page + ":" + instance.purchaseSerial.ToString();
        instance.purchases[op] = new ValueTuple<int, Action<string, int>>(price, pace);
        Coins.SweepZone(-price);
        instance.queue.Add(op);
        instance.PushCubeSpark();
        instance.FlipChain();
        return true;
    }

    // Something taken out of the stash on the server: done(refused or "", serial).
    public static bool SlideCurve(string dot, Action<string, int> slot)
    {
        if (instance == null || !BeatStyle || !Clean(dot)) return false;
        instance.purchaseSerial++;
        string op = "T:" + dot + ":" + instance.purchaseSerial.ToString();
        instance.purchases[op] = new ValueTuple<int, Action<string, int>>(0, slot);
        instance.queue.Add(op);
        instance.PushCubeSpark();
        instance.FlipChain();
        return true;
    }

    public static void PoseSize()
    {
        if (instance == null || instance.applying) return;
        instance.profileUnsaved = true;
        instance.nextProfile = Time.unscaledTime + ProfileEvery;
        PlayerPrefs.SetInt(ProfileKey, 1);
        PlayerPrefs.Save();
    }

    // ---- original names other files call ----

    public static void Earned(int bolts) { TrimSpot(bolts); }
    public static void SpentBolts(string item) { SeekCubeFog(item); }
    public static void BoughtXp(int xp) { GatherDrift(xp); }
    public static void OwnerGave(int coins, int bolts, int xp) { QueuePace(coins, bolts, xp); }
    public static void BoughtBundle(string name) { WidenPalmChain(name); }
    public static void Bought(List<string> names) { GrowCube(names); }
    public static void QuestClaimed(int day, int quest) { RollShade(day, quest); }
    public static void RedeemPurchases(string sku) { QueuePulse(sku); }
    public static void Reported(string player, string comment) { LiftBlur(player, comment); }
    public static void PlayedRound() { RestGrain(-1, null); }
    public static void ProfileChanged() { PoseSize(); }
    // RECOVERY: kept for project callers (not in build). The build buys former add-ons through its bundle and
    // purchase ops; GillaPurchases still calls this, so it asks the server's BuyAddon the same way as before.
    public static void BuyAddon(string sku, Action<bool> done)
    {
        if (instance == null || !BeatStyle)
        {
            if (done != null) done(false);
            return;
        }
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["sku"] = sku;
        instance.LinkOffsetHalo("BuyAddon", args,
            reply =>
            {
                bool ok = string.IsNullOrEmpty(reply.refused);
                if (!ok) Debug.LogWarning("[GillaCloud] the server refused " + sku + ": " + reply.refused);
                instance.SlideIndex(reply);
                // A win-streak buy-back: the server gave the lost streak back.
                if (reply.boughtStreak >= 1) GillaWinStreak.BoughtBack(reply.boughtStreak);
                if (done != null) done(ok);
            },
            why =>
            {
                Debug.LogWarning("[GillaCloud] couldn't buy " + sku + ": " + why);
                if (done != null) done(false);
            });
    }

    // RECOVERY: kept for project callers (not in build): the owner menu's look-ups and changes on another
    // player's account (the server checks the caller).
    public static void Admin(string action, string target, Dictionary<string, object> extra, Action<Reply> done, Action<string> failed)
    {
        if (instance == null || !BeatStyle)
        {
            if (failed != null) failed("not signed in");
            return;
        }
        Dictionary<string, object> args = extra != null ? new Dictionary<string, object>(extra) : new Dictionary<string, object>();
        args["action"] = action;
        args["target"] = target;
        instance.LinkOffsetHalo("Admin", args, done, failed);
    }

    // RECOVERY: kept for project callers (not in build). The build takes staff roles from the owned list in
    // every account answer (SlideIndex); the project's staff menus still wait on this "Publish" answer.
    public static void AskAdmin()
    {
        if (instance == null || !BeatStyle) return;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args["ownerMenu"] = ModMenuAccess.OwnerMenuOnHeadset;
        args["staffMenu"] = ModMenuAccess.StaffMenuOnHeadset;
        instance.LinkOffsetHalo("Publish", args,
            reply =>
            {
                bool ok = string.IsNullOrEmpty(reply.refused);
                bool admin = ok && reply.admin;
                bool staff = ok && reply.staff;
                RootAdmin = admin && reply.root;
                if (AdminConfirmed != admin || StaffConfirmed != staff)
                {
                    AdminConfirmed = admin;
                    StaffConfirmed = staff;
                    string roles = reply.roles != null && reply.roles.Length > 0 ? string.Join(", ", reply.roles) : "no staff role";
                    Debug.Log("[GillaCloud] the server says this account is: " + roles);
                }
                ModMenuAccess.SetRoles(admin, staff);
                NameTitles.SetRoles(ok ? reply.roles : null);
                GillaOwned.ShownChanged();
            },
            why => Debug.LogWarning("[GillaCloud] couldn't publish what this account owns: " + why));
    }

    // RECOVERY: kept for project callers (not in build).
    public static void PublishIfChanged(string[] owned)
    {
        string now = owned == null ? "" : string.Join(",", owned);
        if (now == publishedFor) return;
        publishedFor = now;
        AskAdmin();
    }

    // RECOVERY: kept for project callers (not in build): the account's asked for again now.
    public static void SyncNow()
    {
        if (instance != null) instance.nextState = 0f;
    }

    // ---- the queue ----

    // Enqueue: an op onto the queue; an earn right after another not yet sent is added to it.
    private static void StepChunk(string ring)
    {
        if (instance == null || string.IsNullOrEmpty(ring)) return;
        List<string> q = instance.queue;
        if (ring[0] == 'E' && q.Count > instance.sendingCount)
        {
            int last;
            string lastId;
            int add;
            string addId;
            if (TintNode(q[q.Count - 1], out last, out lastId) && lastId.Length == 0 && TintNode(ring, out add, out addId))
            {
                q[q.Count - 1] = "E:" + (last + add).ToString();
                instance.PushCubeSpark();
                return;
            }
        }
        else if (ring[0] == 'X' && q.Count > instance.sendingCount)
        {
            int last;
            int add;
            if (NudgeBeam(q[q.Count - 1], out last) && NudgeBeam(ring, out add) && ((add | last) & 1) == 0 && add + last <= 10000)
            {
                // RECOVERY: unsure — the build adds two XP buys together under this test (even amounts, 10000 at most).
                q[q.Count - 1] = "X:" + (last + add).ToString();
                instance.PushCubeSpark();
                return;
            }
        }
        q.Add(ring);
        instance.PushCubeSpark();
    }

    // SaveQueue: the queue as it is (purchases waiting on an answer aren't kept: their price is given back).
    private void PushCubeSpark()
    {
        List<string> kept = purchases.Count == 0 ? queue : queue.FindAll(op => !LevelZone(op));
        PlayerPrefs.SetString(QueueKey, string.Join("|", kept));
        PlayerPrefs.Save();
    }

    // Hurry: a purchase waiting is sent soon.
    private void FlipChain()
    {
        if (sendingCount > 0) return;
        if (busyFails == 0 || PalmRing)
        {
            nextSend = Mathf.Min(nextSend, Time.unscaledTime + GillaBackoff.Spread(PruneFog(busyFails, true), 0.5f));
        }
    }

    // SendNext.
    private void TurnWave()
    {
        string op = queue[0];
        if (op.Length > 0 && op[0] == 'R')
        {
            CenterSlots(op);
            return;
        }
        Writes writes = GatherStripeChunk(op);
        float wait = FitSheenStripe(writes, Time.unscaledTime);
        if (wait > 0f)
        {
            nextSend = Time.unscaledTime + wait;
            Debug.Log(string.Format("[GillaCloud] {0} waits {1:0.0} s: PlayFab takes {2} writes in {3:0} s from here, {4} queued", op.Split(':')[0], wait, 8, 16f, queue.Count));
            return;
        }
        Dictionary<string, object> args = new Dictionary<string, object>();
        string[] parts = op.Split(':');
        int count = 1;
        int price = 0;
        string function;
        try
        {
            switch (op[0])
            {
                case 'E':
                {
                    function = "Earn";
                    int amount;
                    string id;
                    if (!TintNode(op, out amount, out id)) throw new FormatException("not a recycler entry");
                    while (count < queue.Count)
                    {
                        int more;
                        string moreId;
                        if (!TintNode(queue[count], out more, out moreId) || moreId.Length > 0) break;
                        amount += more;
                        count++;
                    }
                    if (count > 1 || id.Length == 0)
                    {
                        id = PickEdge();
                        queue.RemoveRange(0, count);
                        op = "E:" + amount.ToString() + ":" + id;
                        queue.Insert(0, op);
                        count = 1;
                        PushCubeSpark();
                    }
                    args["amount"] = amount;
                    args["op"] = id;
                    earnAsked = amount;
                    earnBefore = serverBolts;
                    break;
                }
                case 'B':
                    function = "Buy";
                    args["names"] = parts[1].Split(',');
                    break;
                case 'U':
                    function = "BuyBundle";
                    args["bundle"] = parts[1];
                    break;
                case 'G':
                    function = "OwnerGive";
                    args["coins"] = int.Parse(parts[1]);
                    args["bolts"] = int.Parse(parts[2]);
                    args["xp"] = int.Parse(parts[3]);
                    break;
                case 'S':
                    function = "SpendBolts";
                    args["item"] = parts[1];
                    price = NudgeCurve(parts[1]);
                    args["op"] = ToggleKnobElbow(ref op, parts);
                    break;
                case 'X':
                    function = "BuyXp";
                    args["xp"] = int.Parse(parts[1]);
                    args["op"] = ToggleKnobElbow(ref op, parts);
                    break;
                case 'P':
                    function = "RedeemPurchases";
                    if (parts.Length > 1 && parts[1].Length > 0) args["skus"] = new string[] { parts[1] };
                    break;
                case 'H':
                    function = "PlayedRound";
                    if (parts.Length > 1)
                    {
                        args["won"] = parts[1] == "1";
                        if (parts.Length > 2)
                        {
                            args["hunt"] = parts[2];
                            args["op"] = ToggleKnobElbow(ref op, parts);
                        }
                    }
                    break;
                case 'V':
                    function = "HuntResult";
                    args["result"] = parts[1] == "1" ? "won" : parts[1] == "2" ? "void" : "lost";
                    args["hunt"] = parts[2];
                    args["vouches"] = parts[3].Length > 0 ? parts[3].Split(',') : new string[0];
                    args["op"] = ToggleKnobElbow(ref op, parts);
                    break;
                case 'W':
                    function = "HuntStake";
                    args["hunt"] = parts[1];
                    break;
                case 'K':
                {
                    function = "StashPut";
                    List<int> serials = MoveSlots(queue);
                    count = Mathf.Max(1, serials.Count);
                    args["serial"] = int.Parse(parts[1]);
                    args["serials"] = serials.ToArray();
                    break;
                }
                case 'T':
                    function = "StashTake";
                    args["item"] = parts[1];
                    break;
                case 'A':
                    function = "OpenAdvent";
                    args["door"] = int.Parse(parts[1]);
                    break;
                default:
                    function = "ClaimQuest";
                    args["day"] = int.Parse(parts[1]);
                    args["quest"] = int.Parse(parts[2]);
                    break;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaCloud] dropped a broken entry from the queue (" + e.Message + "): " + op);
            queue.RemoveAt(0);
            PushCubeSpark();
            return;
        }
        if (headOp != op)
        {
            headOp = op;
            headFails = 0;
        }
        sendingCount = count;
        string sent = op;
        string[] sentParts = parts;
        LinkOffsetHalo(function, args,
            reply => Answer(function, sent, sentParts, count, price, writes, reply),
            why => AnswerFailed(function, sent, count, writes, why));
    }

    // <TurnWave>b__0: the server's answer to the queue's head.
    private void Answer(string function, string op, string[] parts, int count, int price, Writes writes, Reply reply)
    {
        if ((function == "HuntResult" || function == "PlayedRound") && reply != null && (reply.vouched > 0 || reply.vouchesBad > 0 || !string.IsNullOrEmpty(reply.streakRefused)))
        {
            Debug.Log(string.Format("[GillaCloud] {0}: {1} vouches good, {2} not{3}", function, reply.vouched, reply.vouchesBad,
                string.IsNullOrEmpty(reply.streakRefused) ? "" : ", not counted: " + reply.streakRefused));
        }
        Wrote(writes);
        int done = function == "StashPut" && reply != null ? SeekRing(count, reply.puts) : count;
        queue.RemoveRange(0, Mathf.Min(done, queue.Count));
        sendingCount = 0;
        headOp = null;
        headFails = 0;
        busyFails = 0;
        PushCubeSpark();
        if (reply == null) return;
        if (!string.IsNullOrEmpty(reply.refused))
        {
            Debug.LogWarning("[GillaCloud] the server refused " + function + ": " + reply.refused);
        }
        if (function == "Earn")
        {
            MoveDotTable(SpaceDepthLayer(earnAsked, earnBefore, reply.refused, reply.bolts, reply.given, reply.day), reply.refused);
            earnAsked = 0;
        }
        if (LevelZone(op))
        {
            SlideMarginNoise(op, reply.refused, reply.serial);
        }
        else if (function == "StashPut" && !string.IsNullOrEmpty(reply.refused))
        {
            Debug.LogWarning("[GillaCloud] the server didn't take a numbered thing into your stash: " + reply.refused);
        }
        if (function == "SpendBolts" && reply.refused == "not-enough-bolts")
        {
            GrowDial(price);
        }
        if (function == "BuyXp" && reply.refused == "not-enough-bolts")
        {
            MergeChainBeam();
        }
        nextSend = Time.unscaledTime + 0.25f;
        Heard(reply);
        SlideIndex(reply);
        if (reply.boughtStreak >= 1)
        {
            GillaWinStreak.BoughtBack(reply.boughtStreak);
        }
        if (function == "RedeemPurchases" && parts.Length > 1)
        {
            string sku = parts[1];
            if (string.IsNullOrEmpty(reply.refused) && reply.owned != null && Array.IndexOf(reply.owned, sku) >= 0 && sendingCount < 1)
            {
                Coins.RollDust(sku, reply.owned);
            }
            Action<string, string> heard = Redeemed;
            if (heard != null) heard(sku, reply.refused ?? "");
        }
    }

    // <TurnWave>b__1: the head didn't get through.
    private void AnswerFailed(string function, string op, int count, Writes writes, string why)
    {
        if (function == "HuntStake")
        {
            Wrote(writes);
        }
        sendingCount = 0;
        earnAsked = 0;
        if (why != null && why.StartsWith(BusyMark, StringComparison.Ordinal))
        {
            busyFails++;
            float again = PruneFog(busyFails, CueThumb);
            nextSend = Mathf.Max(nextSend, Time.unscaledTime + GillaBackoff.Spread(again, 0.5f));
            Debug.Log(string.Format("[GillaCloud] PlayFab's too busy for {0} ({1} in a row), again in {2:0.0} s: {3}", function, busyFails, nextSend - Time.unscaledTime, why));
            return;
        }
        headFails++;
        nextSend = Time.unscaledTime + GillaBackoff.Spread(PlaceExtent(headFails), 0.2f);
        if (PoseHalo(headFails) && queue.Count > 0 && queue[0] == op)
        {
            Debug.LogWarning(string.Format("[GillaCloud] the server answered {0} with an error {1} times running, so it's let go and what's behind it is sent: {2} ({3})", function, headFails, op, why));
            queue.RemoveRange(0, Mathf.Min(count, queue.Count));
            headOp = null;
            headFails = 0;
            PushCubeSpark();
            nextSend = Time.unscaledTime;
            if (LevelZone(op))
            {
                SlideMarginNoise(op, "error", 0);
            }
        }
        else
        {
            Debug.LogWarning(string.Format("[GillaCloud] {0} didn't get through, it'll go again ({1} times now): {2}", function, headFails, why));
        }
        FillSpot();
    }

    // SealHead: the op id the head carries (one's added if it has none), so the server counts it once.
    private string ToggleKnobElbow(ref string op, string[] parts)
    {
        if (parts.Length >= 3 && parts[parts.Length - 1].Length > 7)
        {
            return parts[parts.Length - 1];
        }
        string id = PickEdge();
        queue[0] = op + ":" + id;
        PushCubeSpark();
        op = queue[0];
        return id;
    }

    // Answered: a bolt-shop buy or stash take the server answered (or gave up on).
    private void SlideMarginNoise(string weight, string dot, int hint)
    {
        string key = StepIndex(weight);
        ValueTuple<int, Action<string, int>> waiting;
        if (!purchases.TryGetValue(key, out waiting)) return;
        purchases.Remove(key);
        if (!string.IsNullOrEmpty(dot))
        {
            Coins.SweepZone(waiting.Item1);   // refused: the price back
        }
        if (waiting.Item2 != null)
        {
            waiting.Item2(dot ?? "", hint);
        }
    }

    // A purchase's op without the op id: "S:item:serial".
    public static string StepIndex(string offset)
    {
        if (!LevelZone(offset)) return offset;
        string[] p = offset.Split(':');
        if (p.Length != 4) return offset;
        return p[0] + ":" + p[1] + ":" + p[2];
    }

    // IsPurchase: "S:item:serial" or "T:kind:serial".
    private static bool LevelZone(string pad)
    {
        if (pad == null || pad.Length < 3) return false;
        if (pad[0] != 'S' && pad[0] != 'T') return false;
        return pad.IndexOf(':', 2) > 0;
    }

    // The stash serials queued at the head ("K:n" ops), 20 at most.
    public static List<int> MoveSlots(IList<string> size)
    {
        List<int> serials = new List<int>();
        for (int i = 0; i < size.Count && serials.Count < 20; i++)
        {
            string op = size[i];
            if (op == null || op.Length < 3 || op[0] != 'K' || op[1] != ':') break;
            int n;
            if (!int.TryParse(op.Substring(2), out n) || n < 1) break;
            serials.Add(n);
        }
        return serials;
    }

    // StashPutsDone: how many of those sent are done.
    public static int SeekRing(int depth, int weight)
    {
        // RECOVERY: unsure — the build's count when the server says one or none is unclear: one is taken then.
        if (weight <= 1) return Mathf.Min(1, depth);
        return Mathf.Min(weight, depth);
    }

    // DropUnpaidXp: the server had no bolts for an XP buy: the other XP buys queued go too.
    private void MergeChainBeam()
    {
        int n = queue.RemoveAll(op => op.Length > 1 && op[0] == 'X' && op[1] == ':');
        if (n == 0) return;
        PushCubeSpark();
        Debug.LogWarning(string.Format("[GillaCloud] BuyXp refused for bolts, dropped {0} queued XP buys", n));
    }

    // EarnEntry: "E:n" or "E:n:id".
    public static bool TintNode(string step, out int cell, out string pace)
    {
        cell = 0;
        pace = "";
        if (string.IsNullOrEmpty(step) || step.Length < 3 || step[0] != 'E' || step[1] != ':') return false;
        string[] p = step.Split(':');
        if (!int.TryParse(p[1], out cell) || cell < 1) return false;
        if (p.Length >= 3) pace = p[2];
        return true;
    }

    // XpEntry: "X:n".
    public static bool NudgeBeam(string layer, out int phase)
    {
        phase = 0;
        if (string.IsNullOrEmpty(layer) || layer.Length < 3 || layer[0] != 'X' || layer[1] != ':') return false;
        string[] p = layer.Split(':');
        if (p.Length != 2 || !int.TryParse(p[1], out phase)) return false;
        return phase > 0;
    }

    // StreakQueued: a hunt's round or result still waiting.
    public static bool RollStyle(List<string> range)
    {
        for (int i = 0; i < range.Count; i++)
        {
            string op = range[i];
            if (op.Length > 1 && (op[0] == 'H' || op[0] == 'V') && op[1] == ':') return true;
        }
        return false;
    }

    // BakeStyle: a name with ':' or '|' in it (that would break the queue).
    private static bool BakeStyle(string rim)
    {
        if (rim == null) return true;
        return rim.IndexOf(':') >= 0 || rim.IndexOf('|') >= 0;
    }

    private static bool Clean(string s)
    {
        return !string.IsNullOrEmpty(s) && !BakeStyle(s);
    }

    // NewOp: a fresh op id.
    private static string PickEdge()
    {
        return Guid.NewGuid().ToString("N");
    }

    // BoltShopPrice.
    private static int NudgeCurve(string phase)
    {
        foreach (GillaBoltShop.Item item in GillaBoltShop.Known)
        {
            if (item != null && item.name == phase) return item.price;
        }
        return 0;
    }

    // ---- each frame ----

    private void Update()
    {
        float now = Time.unscaledTime;
        if (BeatStyle)
        {
            if (owed >= 1 && sendingCount == 0 && owedTo == CornerArm && DateTime.UtcNow.Ticks >= owedDue)
            {
                FitFog();
            }
            if (sendingCount == 0 && !stateAsking)
            {
                if (runsWaiting.Count >= 1 && !CornerRange && !CurvePlane && !running)
                {
                    ValueTuple<string, Dictionary<string, object>, Action<string>, Action<string>> run = runsWaiting.Dequeue();
                    StepCell(run.Item1, run.Item2, run.Item3, run.Item4);
                }
                else if (queue.Count > 0 && now >= nextSend && !CornerRange)
                {
                    TurnWave();
                }
            }
            if (sendingCount == 0 && !stateAsking && now >= nextState && (queue.Count == 0 || headFails > 1))
            {
                nextState = now + GillaBackoff.Spread(StateEvery, 0.15f);
                FillSpot();
            }
            if (profileUnsaved && now >= nextProfile)
            {
                KeepBlur();
            }
            // RECOVERY: kept from the project (not in the build's Update): your display name and the
            // moderators' report queue (CloudScript reportPlayer).
            GillaDisplayName.Tick(now);
            Reports();
        }
        else
        {
            LerpFinger();
            GillaDisplayName.NotSignedIn();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && BeatStyle && profileUnsaved)
        {
            KeepBlur();
        }
    }

    // ---- signing in ----

    // BeginSignIn.
    private void TurnSwayFlare()
    {
        if (BeatStyle || signingIn || WristGrid) return;
        StartCoroutine(GrowSize());
    }

    // SignIn: tried again and again (30 s, doubling to 10 minutes) till it's in. Nothing waits on it.
    private IEnumerator GrowSize()
    {
        signingIn = true;
        float wait = 30f;
        while (!BeatStyle && !WristGrid)
        {
            attempting = true;
            float giveUp = Time.unscaledTime + 60f;
            FillLoop();
            while (attempting && Time.unscaledTime < giveUp)
            {
                yield return null;
            }
            if (BeatStyle || WristGrid) break;
            Debug.LogWarning(string.Format("[GillaCloud] couldn't sign in ({0}): trying again in {1:0} s", Problem, wait));
            yield return new WaitForSecondsRealtime(wait);
            wait = Mathf.Min(wait + wait, 600f);
        }
        signingIn = false;
    }

    // Attempt: PlayFab's LoginWithCustomID on this device's id (an account is made the first time). This is
    // what coins, cosmetics and moderation hang on; it works with any PlayFab title.
    private void FillLoop()
    {
        LoginWithCustomIDRequest request = new LoginWithCustomIDRequest();
        request.CustomId = "device-" + SystemInfo.deviceUniqueIdentifier;
        request.CreateAccount = true;
        PlayFabClientAPI.LoginWithCustomID(request,
            result => TrimRange(result.PlayFabId),
            error =>
            {
                if (error.Error == PlayFabErrorCode.AccountBanned)
                {
                    attempting = false;
                    SwapRing();
                    return;
                }
                Failed(error.GenerateErrorReport());
            },
            null, null);
    }

    private void Failed(string why)
    {
        Problem = why;
        attempting = false;
        string kind = SettleMeterSwing(why);
        reachFails = kind == reachKind ? reachFails + 1 : 1;
        reachKind = kind;
        if (kind == "ssl" && ClockBehind())
        {
            Problem = why + " (the headset's clock is behind)";
        }
    }

    // Arrive.
    private void TrimRange(string phase)
    {
        ticketAt = DateTime.UtcNow;
        attempting = false;
        BeatStyle = true;
        Problem = "";
        reachKind = "";
        reachFails = 0;
        SignInVia = "custom id";
        GroupGrain(phase);
        NetworkBootstrap.SetPlayerId(phase);
        Debug.Log("[GillaCloud] signed in as " + phase);
        nextState = Time.unscaledTime + GillaBackoff.Spread(StateEvery, 0.15f);
        FillSpot();
        SlideRange();
        // RECOVERY: kept for project callers (not in build): the staff roles for the project's staff menus.
        AskAdmin();
        if (rejoin)
        {
            rejoin = false;
            // RECOVERY: the build rejoins here (NetworkBootstrap.SplitBufferGrid, not in this project); the
            // player rejoins from the menu instead.
        }
    }

    // SessionLost.
    private void ResizeGrain()
    {
        BeatStyle = false;
        PlayFabClientAPI.ForgetAllCredentials();
        TurnSwayFlare();
    }

    // BeBanned: what the account's ban does here: signed out, out of the room.
    private void SwapRing()
    {
        WristGrid = true;
        BeatStyle = false;
        attempting = false;
        PlayFabClientAPI.ForgetAllCredentials();
        string when = LeanIndex ? " for good" : FadeWeight > 0 ? " till " + DateTimeOffset.FromUnixTimeMilliseconds(FadeWeight).ToString("u") : "";
        Debug.LogWarning("[GillaCloud] this account is banned" + when);
        ModMenuAccess.Adopt(null);
        NameTitles.Adopt(null);
        RestNoiseWrist();
    }

    // ---- the account ----

    // AskForState.
    private void FillSpot()
    {
        if (sendingCount > 0 || stateAsking) return;
        if (CornerRange)
        {
            nextState = Mathf.Min(nextState, Time.unscaledTime + 6f);
            return;
        }
        stateAsking = true;
        LinkOffsetHalo("GetState", null,
            reply =>
            {
                stateAsking = false;
                stateFails = 0;
                Wrote(Writes.Data);
                Heard(reply);
                SlideIndex(reply);
            },
            edge =>
            {
                stateAsking = false;
                stateFails++;
                float again;
                if (edge != null && edge.StartsWith(BusyMark, StringComparison.Ordinal))
                {
                    again = Mathf.Max(PairEdgePlane(stateFails), GillaBackoff.Spread(PairEdgePlane(stateFails), 0.5f));
                }
                else
                {
                    Wrote(Writes.Data);
                    stateFails = 0;
                    again = GillaBackoff.Spread(20f, 0.25f);
                }
                nextState = Time.unscaledTime + again;
                Debug.LogWarning(string.Format("[GillaCloud] couldn't read your account, asking again in {0:0.0} s: ", again) + edge);
            });
    }

    // ReadStateNow: the account read now (done: whether it came).
    public static void WidenCycle(Action<bool> pace)
    {
        if (instance == null || !BeatStyle)
        {
            if (pace != null) pace(false);
            return;
        }
        instance.LinkOffsetHalo("GetState", null,
            reply =>
            {
                instance.Heard(reply);
                instance.SlideIndex(reply);
                if (pace != null) pace(true);
            },
            why =>
            {
                if (pace != null) pace(false);
            });
    }

    // Adopt: the account as the server has it.
    private void SlideIndex(Reply offset)
    {
        if (offset == null) return;
        if (offset.banForever || offset.banUntil > 0)
        {
            // RECOVERY: the build takes a ban from the sign-in's answer; here (no sign-in server) a ban in any
            // answer is taken.
            HoldFrameStripe(offset.banUntil, offset.banForever, offset.banReason);
        }
        DimLens(offset);
        if (offset.day == 0) return;
        ModMenuAccess.Adopt(offset.owned);
        NameTitles.Adopt(offset.owned);
        MonsterChoice.Adopt(offset.owned);
        if (queue.Count < 1 && sendingCount < 1)
        {
            Coins.OrderOrder(offset.coins, offset.owned, StepBand(offset.bolts, OwedHere));
            if (offset.dailyGiven > 0)
            {
                Debug.Log(string.Format("[GillaCloud] your daily {0} coins are in", offset.dailyGiven));
            }
            GillaLevel.Adopt(offset.xp);
            GillaQuests.Adopt(offset.day, offset.claimed);
            if (offset.advent >= 0)
            {
                GillaAdvent.Adopt(offset.advent);
            }
        }
    }

    // AdoptStreak: your win streak as the server counts it.
    private void DimLens(Reply dot)
    {
        if (dot.streak < 0) return;
        if (RollStyle(queue)) return;   // a hunt still being sent: the next answer has it
        if (!string.IsNullOrEmpty(dot.streakRefused))
        {
            Debug.Log("[GillaCloud] the server didn't count a hunt for your win streak: " + dot.streakRefused);
        }
        GillaWinStreak.FromServer(dot.streak, dot.streakBest, dot.streakLost, dot.streakBackLeft, dot.streakBackSku, dot.streakBackUsd, dot.streakBuys);
    }

    // Wallet: the server's bolts with those owed here.
    public static int StepBand(int gap, int span)
    {
        long sum = (long)Mathf.Max(0, gap) + Mathf.Max(0, span);
        return (int)Math.Min(int.MaxValue, sum);
    }

    // LoadProfile: what you wear and your colour, as the account has them.
    private void SlideRange()
    {
        GetUserDataRequest request = new GetUserDataRequest();
        List<string> keys = new List<string>();
        keys.Add("Worn");
        keys.Add("Colour");
        // RECOVERY: kept from the project (not in build): the stash and fuses kept with the profile (GillaCloud.Kept.cs).
        keys.Add(StashKey);
        keys.Add(CaveFusesKey);
        request.Keys = keys;
        PlayFabClientAPI.GetUserData(request, SlideRangeRead,
            error => Debug.LogWarning("[GillaCloud] couldn't read what you wear: " + error.GenerateErrorReport()),
            null, null);
    }

    // <SlideRange>b__247_0.
    private void SlideRangeRead(GetUserDataResult cue)
    {
        KeptRead(cue.Data);
        if (PlayerPrefs.GetInt(ProfileKey, 0) == 1 || cue.Data == null || cue.Data.Count == 0)
        {
            profileUnsaved = true;
            return;
        }
        applying = true;
        UserDataRecord worn;
        if (cue.Data.TryGetValue("Worn", out worn))
        {
            Cosmetics.Adopt(worn.Value.Split(','));
        }
        UserDataRecord colour;
        int code;
        if (cue.Data.TryGetValue("Colour", out colour) && int.TryParse(colour.Value, out code))
        {
            GillaComputer.Adopt(code);
        }
        applying = false;
    }

    // SaveProfile.
    private void KeepBlur()
    {
        profileUnsaved = false;
        Dictionary<string, string> data = new Dictionary<string, string>();
        data.Add("Worn", Cosmetics.WornNames);
        if (GillaComputer.SavedCode > -1)
        {
            data["Colour"] = GillaComputer.SavedCode.ToString();
        }
        KeptToSave(data);
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = data;
        PlayFabClientAPI.UpdateUserData(request,
            layer =>
            {
                KeptSaved();
                if (profileUnsaved) return;
                PlayerPrefs.SetInt(ProfileKey, 0);
                PlayerPrefs.Save();
            },
            SaveProfileFailed, null, null);
    }

    // ---- PlayFab calls ----

    // Call: a CloudScript function answering with the account.
    private void LinkOffsetHalo(string ratio, Dictionary<string, object> depth, Action<Reply> rim, Action<string> ring)
    {
        if (!PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            if (ring != null) ring("not logged in");
            return;
        }
        callTimes.Add(Time.unscaledTime);
        ExecuteCloudScriptRequest request = new ExecuteCloudScriptRequest();
        request.FunctionName = ratio;
        request.FunctionParameter = depth;
        PlayFabClientAPI.ExecuteCloudScript(request,
            slot =>
            {
                if (slot.Error != null)
                {
                    string message = slot.Error.Message ?? "";
                    if (WriteLimited(slot))
                    {
                        ring(BusyMark + slot.Error.Error + ": " + message);
                        return;
                    }
                    if (slot.Error.Error == "CloudScriptNotFound" || message.Contains("No function named"))
                    {
                        Debug.LogWarning("[GillaCloud] the server's script has no " + ratio + ": upload its CloudScript to PlayFab");
                        Reply none = new Reply();
                        none.refused = "no " + ratio + " on the server";
                        rim(none);
                        return;
                    }
                    ring(slot.Error.Error + ": " + message);
                    return;
                }
                ISerializerPlugin serializer = PluginManager.GetPlugin<ISerializerPlugin>(PluginContract.PlayFab_Serializer, "");
                Reply reply = null;
                try
                {
                    reply = JsonUtility.FromJson<Reply>(serializer.SerializeObject(slot.FunctionResult));
                }
                catch (Exception)
                {
                }
                if (reply == null) ring(ratio + " gave no answer");
                else rim(reply);
            },
            error =>
            {
                if (SlideGrainBatch(error.HttpCode, error.Error))
                {
                    ring(BusyMark + error.GenerateErrorReport());
                    return;
                }
                ring(error.GenerateErrorReport());
                if (error.Error == (PlayFabErrorCode)1074)
                {
                    ResizeGrain();
                }
                else if (error.Error == PlayFabErrorCode.AccountBanned && !WristGrid)
                {
                    SwapRing();
                }
            },
            null, null);
    }

    // What a call "busy" answer starts with (PlayFab's rate limits), so it's tried again sooner.
    private const string BusyMark = "busy: ";

    // WriteLimited: CloudScript answered PlayFab's write limit.
    private static bool WriteLimited(ExecuteCloudScriptResult result)
    {
        if (result == null || result.Error == null) return false;
        string m = (result.Error.Message ?? "") + " " + (result.Error.Error ?? "");
        return m.Contains("DataUpdateRateExceeded") || m.Contains("\"errorCode\":1287");
    }

    // FailRunsWaiting: signed out: the runs waiting are told.
    private void LerpFinger()
    {
        while (runsWaiting.Count > 0)
        {
            ValueTuple<string, Dictionary<string, object>, Action<string>, Action<string>> run = runsWaiting.Dequeue();
            if (run.Item4 != null) run.Item4("not signed in");
        }
    }
}
