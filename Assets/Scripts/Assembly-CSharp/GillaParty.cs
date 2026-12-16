// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project. The shipped build's GillaParty (members, invites, a leader whose room
// the party follows) kept its parties on the game's own server; this project's is the user's own design,
// with the build's names:
//  - Each player keeps their own copy of their party on the headset (PlayerPrefs "Gilla.Party": the
//    leader and the members' PlayFab ids and names, and a version). The leader's copy is the party.
//  - Everything between party members goes as messages in the room (NetworkApe.RPC_Party, from your own
//    ape to one player): invites, answers, the roster, leaving, kicks and moves. So you invite, answer
//    and leave from the computer's PARTY page (GillaComputer.Party.cs), which lists your friends. A friend
//    in your room is asked there and then; one online in another room is asked through your presence
//    (GillaFriends: FarAsks / FarAsk, from a public room), and their yes takes them to your room first.
//    Whenever the leader meets members in a room the roster is sent again (Alive), so changes made
//    while apart reach everyone.
//  - When the leader joins a room from the computer, the members next to the computer go too
//    (NetworkBootstrap.PartyJoin): a public join finds (GillaOnline.FindRoomFor) or makes a public room
//    with places for everyone and sends them there (Go); a code is looked at by the leader first, the
//    members waiting (StandBy) for the leader's word, which goes through the leader's public PlayFab
//    data ("Gilla.PartyGo", read with GetUserData). Too small: "LOBBY TOO BIG FOR SERVER", nobody moves;
//    full: "SERVER FULL". Members away from the computer stay where they are.
// Nothing here needs a server function, and with nobody else in the room nothing is sent.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class GillaParty : MonoBehaviour
{
    public const int MostMembers = 6;
    private const string SaveKey = "Gilla.Party";
    public const string WordKey = "Gilla.PartyGo";
    private const float InviteLasts = 120f;
    private const float AliveEvery = 5f;
    private const float AliveWatched = 2f;
    private const float WatchedFor = 20f;
    private const float WordEvery = 2f;
    private const float WordWait = 45f;
    private const float AnswerWait = 10f;
    private const float NearReach = 3f;

    // What travels in RPC_Party.
    public const byte MsgInvite = 1;
    public const byte MsgAccept = 2;
    public const byte MsgDecline = 3;
    public const byte MsgRoster = 4;
    public const byte MsgLeave = 5;
    public const byte MsgKick = 6;
    public const byte MsgGo = 7;
    public const byte MsgStandBy = 8;
    public const byte MsgEnded = 9;

    [Serializable]
    public class Member
    {
        public string id;
        public string name;
        public bool lead;
    }

    [Serializable]
    public class Ask
    {
        public string id;
        public string name;
        [NonSerialized] public float at;
        // A friend's invite from another room (FarAsk), or yours to a friend in another room (Invite): it
        // goes through the leader's presence (GillaFriends), with the leader's public room to go to.
        [NonSerialized] public bool far;
        [NonSerialized] public string code;
        [NonSerialized] public int kind;
    }

    // Where the leader is, when you can see it (in your room).
    [Serializable]
    public class Where
    {
        public bool on;
        public int kind;
        public int players;
        public int most;
        public string code;
    }

    [Serializable]
    public class State
    {
        public string leader = "";
        public string refused = "";
        public List<Member> members = new List<Member>();
        public List<Ask> invited = new List<Ask>();
        public List<Ask> asks = new List<Ask>();
        public Where at = new Where();
        public bool ended;
        public long now;
        public int ver;
    }

    // The leader's word to the party, in the leader's public PlayFab data.
    [Serializable]
    private class Reply
    {
        public string did;
        public string name;
        public string refused;
        public long t;
        public string code;
        public int kind;
        public bool vis;
    }

    [Serializable]
    private class Saved
    {
        public string leader;
        public int ver;
        public List<Member> members = new List<Member>();
    }

    public enum RoomForParty
    {
        Fits,
        Move,
        Tell
    }

    private sealed class Waiting
    {
        public string leader;
        public NetworkBootstrap.Lobby kind;
        public string code;
        public long since;
        public float until;
    }

    private static GillaParty instance;
    private static State now = new State();
    public static State Preview;
    public static string TestYou;
    // Tests: what would be sent (target, kind, a, b, n) instead of RPCs, a join instead of NetworkBootstrap's, a move.
    public static Action<PlayerRef, byte, string, string, int> TestSend;
    public static Action<NetworkBootstrap.Lobby, string, bool> TestJoin;
    public static Action TestMove;

    private bool busy;
    private bool started;
    private bool wasWatched;
    private float nextLook;
    private float watchedAt = -999f;
    private float aliveAt;
    private float followedAt;
    private string followed;
    private Waiting waiting;
    private float busyUntil;
    private readonly HashSet<string> askSeen = new HashSet<string>();
    // Far invites already answered (not taken again from the leader's presence till then), and a yes to one on
    // its way: going to the leader's room, the yes sent once their ape is there.
    private readonly Dictionary<string, float> farDone = new Dictionary<string, float>();
    private Ask farJoin;
    private float farJoinUntil;
    private const float FarJoinWait = 45f;
    private float noRoomSince = -1f;
    private float movedAt = -999f;
    private string leadRoom;
    private bool told;
    private readonly Dictionary<string, int> movedFor = new Dictionary<string, int>();
    private readonly HashSet<string> notComing = new HashSet<string>();
    private RoomForParty lastFit = RoomForParty.Fits;

    public static State Now { get { return Preview ?? now; } }
    public static int Version { get; private set; }
    public static bool Heard { get; private set; }
    public static string Said { get; private set; } = "";
    public static float SaidAt { get; private set; } = -999f;
    public static bool Busy { get { return instance != null && (instance.busy || instance.waiting != null); } }
    public static int Looks { get; private set; }
    public static int Moves { get; private set; }
    public static GillaFriends.Friend FollowedTo { get; private set; }

    public static string You
    {
        get { return !string.IsNullOrEmpty(TestYou) ? TestYou : NetworkBootstrap.PlayerId; }
    }

    public static bool InParty
    {
        get
        {
            State s = Now;
            return s.members != null && s.members.Count >= 2 && !string.IsNullOrEmpty(s.leader) && s.members.Exists(m => m != null && m.id == You);
        }
    }

    public static bool Leading
    {
        get { return InParty && Now.leader == You; }
    }

    public static string LeaderName
    {
        get
        {
            State s = Now;
            Member m = s.members != null ? s.members.Find(x => x != null && x.id == s.leader) : null;
            return m != null ? Who(m.name) : "";
        }
    }

    public static bool IsMember(string id)
    {
        return !string.IsNullOrEmpty(id) && Now.members != null && Now.members.Exists(m => m != null && m.id == id);
    }

    public static bool IsInvited(string id)
    {
        return !string.IsNullOrEmpty(id) && Now.invited != null && Now.invited.Exists(m => m != null && m.id == id);
    }

    // The leader's ape is in your room.
    public static bool WithLeader
    {
        get { return InParty && !Leading && ApeHere(Now.leader); }
    }

    // The party's last public move needed a room of its own (none it could see had places for it).
    public static bool WantsOwnRoom
    {
        get { return instance != null && Leading && instance.lastFit == RoomForParty.Move; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        now = new State();
        Preview = null;
        Version = 0;
        Heard = false;
        Said = "";
        SaidAt = -999f;
        Looks = 0;
        Moves = 0;
        FollowedTo = null;
        TestYou = null;
        TestSend = null;
        TestJoin = null;
        TestMove = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Make()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GillaParty");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaParty>();
        instance.Load();
    }

    // The party page is showing: keep everything fresh.
    public static void Watched()
    {
        if (instance == null) return;
        instance.watchedAt = Time.unscaledTime;
        if (!instance.wasWatched) instance.aliveAt = 0f;
        instance.wasWatched = true;
    }

    public static void Refresh()
    {
        if (instance == null) return;
        instance.aliveAt = 0f;
        instance.movedFor.Clear();
    }

    private void Load()
    {
        started = true;
        now = new State();
        string json = PlayerPrefs.GetString(SaveKey, "");
        if (json.Length > 0)
        {
            try
            {
                Saved saved = JsonUtility.FromJson<Saved>(json);
                if (saved != null && saved.members != null)
                {
                    now.leader = saved.leader ?? "";
                    now.ver = saved.ver;
                    now.members = saved.members.FindAll(m => m != null && !string.IsNullOrEmpty(m.id));
                }
            }
            catch (Exception)
            {
            }
        }
        Heard = true;
        Changed();
    }

    private static void Save()
    {
        Saved saved = new Saved();
        saved.leader = now.leader;
        saved.ver = now.ver;
        saved.members = now.members;
        PlayerPrefs.SetString(SaveKey, InPartyOf(now) ? JsonUtility.ToJson(saved) : "");
        PlayerPrefs.Save();
    }

    private static bool InPartyOf(State s)
    {
        return s != null && s.members != null && s.members.Count >= 2 && !string.IsNullOrEmpty(s.leader);
    }

    private static void Changed()
    {
        Version = Version + 1;
        now.now = GillaModeration.ServerNowMs;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (wasWatched && t - watchedAt > WatchedFor) wasWatched = false;
        if (busy && t > busyUntil)
        {
            busy = false;
            Say("NO ANSWER");
        }
        // invites run out
        if (now.asks.RemoveAll(a => a == null || t - a.at > InviteLasts) > 0) Changed();
        if (now.invited.RemoveAll(a => a == null || t - a.at > InviteLasts) > 0) Changed();
        Alive(t);
        Follow(t);
        Lead(t);
        FarJoin(t);
    }

    // A yes to a friend's invite from another room: once you're in their room with them, the yes goes to them
    // as any other (MsgAccept); too long and it's given up.
    private void FarJoin(float t)
    {
        if (farJoin == null) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkApe leader = ApeOf(farJoin.id);
        if (leader != null && boot != null && !boot.Joining)
        {
            Ask ask = farJoin;
            farJoin = null;
            if (InParty) LeaveNow(false);
            SendTo(leader.Owner, MsgAccept, You, GillaName.Real, 0);
            busy = true;
            busyUntil = t + AnswerWait;
            Say("JOINING " + Who(ask.name) + "'S PARTY...");
            Changed();
            return;
        }
        if (t > farJoinUntil)
        {
            Say("COULDN'T GET TO " + Who(farJoin.name));
            farJoin = null;
            Changed();
        }
    }

    // Who you've asked from here into your party who's in another room (your presence carries it to them:
    // GillaFriends), as PlayFab ids with commas between.
    public static string FarAsks
    {
        get
        {
            if (instance == null || now.invited == null) return "";
            float t = Time.unscaledTime;
            List<string> ids = new List<string>();
            foreach (Ask a in now.invited)
            {
                if (a != null && a.far && !string.IsNullOrEmpty(a.id) && t - a.at <= InviteLasts) ids.Add(a.id);
            }
            ids.Sort(StringComparer.Ordinal);
            return string.Join(",", ids.ToArray());
        }
    }

    // A friend's presence says they've asked you into their party (GillaFriends.TakePlace): an invite as if
    // they'd asked you in your room, with their room (a public one, or none) to go to on a yes.
    public static void FarAsk(string leaderId, string name, string code, int kind)
    {
        if (instance == null || string.IsNullOrEmpty(leaderId) || leaderId == You) return;
        if (GillaFriends.IsBlocked(leaderId) || IsMember(leaderId)) return;
        float t = Time.unscaledTime;
        float until;
        if (instance.farDone.TryGetValue(leaderId, out until) && t < until) return;
        Ask old = now.asks.Find(x => x != null && x.id == leaderId);
        if (old != null)
        {
            old.code = code;
            old.kind = kind;
            if (ApeOf(leaderId) == null) old.far = true;
            return;
        }
        now.asks.Add(new Ask { id = leaderId, name = name, at = t, far = true, code = code, kind = kind });
        if (instance.askSeen.Add(leaderId + "@" + Mathf.FloorToInt(t / InviteLasts)))
        {
            Notice("PARTY INVITE", Who(name) + " ASKS YOU TO THEIR PARTY: SEE THE COMPUTER", -1);
        }
        Changed();
    }

    // Why a friend who isn't in your room can't be asked from here (null: they can, through your presence).
    private static string FarRefusal(string id, string name)
    {
        GillaFriends.Friend f = GillaFriends.FriendOf(id);
        if (f == null) return Who(name) + " HAS TO BE IN YOUR ROOM";
        if (!f.on) return Who(name) + " IS OFFLINE";
        if (GillaFriends.Offline) return "YOU APPEAR OFFLINE: THEY CAN'T SEE IT";
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null || boot.Runner == null || !boot.Runner.IsRunning || boot.Joining) return "GET IN A ROOM FIRST";
        if (!boot.IsPublicRoom) return "ASK FRIENDS FROM A PUBLIC ROOM";
        return null;
    }

    private float NextEvery()
    {
        return wasWatched ? AliveWatched : AliveEvery;
    }

    // The leader, meeting members in a room: the roster to whoever hasn't had this version of it.
    private void Alive(float t)
    {
        if (t < aliveAt) return;
        aliveAt = t + NextEvery();
        if (!Leading) return;
        List<GillaFriends.Friend> here = new List<GillaFriends.Friend>();
        OthersOnline(t, null, here);
        foreach (GillaFriends.Friend f in here)
        {
            int toldVer;
            if (movedFor.TryGetValue(f.id, out toldVer) && toldVer == now.ver) continue;
            movedFor[f.id] = now.ver;
            SendRoster(f.id);
        }
        Where at = now.at;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        bool on = boot != null && boot.Runner != null && boot.Runner.IsRunning && !boot.Joining;
        at.on = on;
        at.kind = boot != null ? (int)boot.Kind : 0;
        at.players = boot != null ? boot.PlayerCount : 0;
        at.most = on ? NetworkBootstrap.PlacesIn(boot.Runner.SessionInfo) : 0;
        at.code = on ? boot.RoomLabel : "";
    }

    private static string Who(string name)
    {
        return string.IsNullOrEmpty(name) ? "SOMEONE" : name.Trim().ToUpperInvariant();
    }

    private static NetworkApe ApeOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && !a.IsLocal && a.AccountId == id) return a;
        }
        return null;
    }

    // Whether this player's ape is in your room.
    private static bool ApeHere(string id)
    {
        return ApeOf(id) != null;
    }

    // Members (not you, not in skip) whose apes are in your room; into gets them as friends there.
    private static int OthersOnline(float t, HashSet<string> skip, List<GillaFriends.Friend> into)
    {
        int n = 0;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        foreach (Member m in now.members)
        {
            if (m == null || m.id == You || (skip != null && skip.Contains(m.id))) continue;
            NetworkApe a = ApeOf(m.id);
            if (a == null) continue;
            n++;
            if (into != null && !into.Exists(x => x.id == m.id))
            {
                into.Add(new GillaFriends.Friend { id = m.id, name = m.name, on = true, known = true, code = boot != null ? boot.RoomLabel : "", kind = boot != null ? (int)boot.Kind : 0 });
            }
        }
        return n;
    }

    // The members here next to the computer (or to you, the leader at it): the ones a move takes along.
    public static List<NetworkApe> NearComputer()
    {
        List<NetworkApe> near = new List<NetworkApe>();
        if (!Leading) return near;
        Bounds corner = GillaComputer.Corner;
        corner.Expand(1f);
        NetworkApe me = NetworkApe.Local;
        Vector3 mine = me != null && me.head != null ? me.head.position : (Camera.main != null ? Camera.main.transform.position : corner.center);
        if (instance != null) instance.notComing.Clear();
        foreach (Member m in now.members)
        {
            if (m == null || m.id == You) continue;
            NetworkApe a = ApeOf(m.id);
            if (a == null) continue;
            Vector3 at = a.head != null ? a.head.position : a.transform.position;
            Vector3 flat = at;
            flat.y = corner.center.y;
            if (corner.Contains(flat) || (at - mine).sqrMagnitude <= NearReach * NearReach)
            {
                near.Add(a);
            }
            else if (instance != null)
            {
                instance.notComing.Add(m.id);
            }
        }
        return near;
    }

    // Whether a room has places for the members still to come.
    public static RoomForParty RoomFor(int missing, int free, bool open, bool isPublic)
    {
        if (missing <= 0) return RoomForParty.Fits;
        if (open && free >= missing) return RoomForParty.Fits;
        return isPublic ? RoomForParty.Move : RoomForParty.Tell;
    }

    // Members: waiting for the leader's word on a room the leader's looking at.
    private void Follow(float t)
    {
        if (waiting == null) return;
        if (!InParty || Now.leader != waiting.leader)
        {
            waiting = null;
            return;
        }
        if (t > waiting.until)
        {
            waiting = null;
            Notice("PARTY", "YOUR LEADER DIDN'T SAY WHERE TO GO", -1);
            return;
        }
        if (busy || t < nextLook) return;
        nextLook = t + WordEvery;
        Look();
    }

    public static void FollowForTest(float t)
    {
        if (instance != null) instance.Follow(t);
    }

    public static void ResetFollowForTest()
    {
        if (instance == null) return;
        instance.waiting = null;
        instance.followed = null;
        FollowedTo = null;
    }

    // Reads the leader's word (their public PlayFab data).
    private void Look()
    {
        if (waiting == null) return;
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            return;   // not signed in: the word can't be read, the wait runs out
        }
        busy = true;
        busyUntil = Time.unscaledTime + 15f;
        GetUserDataRequest request = new GetUserDataRequest();
        request.PlayFabId = waiting.leader;
        request.Keys = new List<string> { WordKey };
        PlayFabClientAPI.GetUserData(request,
            r => WordHeard(GillaModeration.ValueOf(r, WordKey)),
            e =>
            {
                if (e.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) GillaModeration.Hammered();
                WordFailed(e.GenerateErrorReport());
            },
            null, null);
    }

    private void WordHeard(string json)
    {
        busy = false;
        Looks = Looks + 1;
        if (waiting == null || string.IsNullOrEmpty(json)) return;
        Reply word = null;
        try { word = JsonUtility.FromJson<Reply>(json); } catch (Exception) { }
        if (word == null || word.t < waiting.since - 5000L) return;   // an older word
        Waiting w = waiting;
        waiting = null;
        if (!string.IsNullOrEmpty(word.refused))
        {
            Notice("PARTY", word.refused.ToUpperInvariant(), -1);
            return;
        }
        if (string.IsNullOrEmpty(word.code)) return;
        Move((NetworkBootstrap.Lobby)Mathf.Clamp(word.kind, 0, 3), word.code, word.vis, w.leader);
    }

    private void WordFailed(string why)
    {
        busy = false;
        nextLook = Time.unscaledTime + WordEvery * 2f;
    }

    // Goes where the leader said.
    private void Move(NetworkBootstrap.Lobby kind, string code, bool visible, string leader)
    {
        movedAt = Time.unscaledTime;
        followed = leader;
        followedAt = Time.unscaledTime;
        Moves = Moves + 1;
        FollowedTo = new GillaFriends.Friend { id = leader, name = LeaderName, on = true, known = true, code = code, kind = (int)kind };
        Say("FOLLOWING " + LeaderName + " TO " + NetworkBootstrap.Said(code, kind));
        if (TestMove != null) TestMove();
        if (TestJoin != null)
        {
            TestJoin(kind, code, visible);
            return;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null) boot.FollowParty(kind, code, visible);
    }

    // The leader's side each frame: nothing to do but forget a look that's gone on too long.
    private void Lead(float t)
    {
        if (leadRoom != null && t - movedAt > WordWait + 15f)
        {
            leadRoom = null;
        }
        if (noRoomSince < 0f && Leading)
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot != null && (boot.Runner == null || !boot.Runner.IsRunning)) noRoomSince = t;
        }
        else if (noRoomSince >= 0f)
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot != null && boot.Runner != null && boot.Runner.IsRunning) noRoomSince = -1f;
        }
    }

    // The leader got into the room it went to look at for the party: is there room for them all?
    public static RoomForParty LeadIn(float t, string room, bool isPublic, int places, int taken, int apes, bool open)
    {
        RoomForParty fit = RoomFor(apes, places - taken, open, isPublic);
        if (instance != null)
        {
            instance.lastFit = fit;
            instance.leadRoom = fit == RoomForParty.Fits ? room : null;
            instance.told = fit == RoomForParty.Tell;
        }
        return fit;
    }

    public static RoomForParty LeadForTest(float t, string room, bool isPublic, int places, int taken, int apes, bool open)
    {
        return LeadIn(t, room, isPublic, places, taken, apes, open);
    }

    public static void ResetLeadForTest()
    {
        if (instance == null) return;
        instance.leadRoom = null;
        instance.told = false;
        instance.lastFit = RoomForParty.Fits;
    }

    // Moves: the members here go to (kind, code) now.
    public static void Go(List<NetworkApe> who, NetworkBootstrap.Lobby kind, string code, bool visible)
    {
        if (who == null || !Leading) return;
        int n = 0;
        foreach (NetworkApe a in who)
        {
            if (a == null || !a.isActiveAndEnabled) continue;
            SendTo(a.Owner, MsgGo, code, ((int)kind).ToString(), visible ? 1 : 0);
            n++;
        }
        Moves = Moves + 1;
        if (instance != null) instance.movedAt = Time.unscaledTime;
        if (TestMove != null) TestMove();
        Say(n > 0 ? "YOUR PARTY IS COMING (" + n + ")" : "");
    }

    // Moves: the members here wait for your word on (kind, code).
    public static void StandBy(List<NetworkApe> who, NetworkBootstrap.Lobby kind, string code)
    {
        if (who == null || !Leading) return;
        foreach (NetworkApe a in who)
        {
            if (a == null) continue;
            SendTo(a.Owner, MsgStandBy, code, ((int)kind).ToString(), 0);
        }
        if (instance != null)
        {
            instance.movedAt = Time.unscaledTime;
            instance.leadRoom = code;
        }
        Say("LOOKING AT " + NetworkBootstrap.Said(code, kind) + " FOR THE PARTY");
    }

    // The leader's word to the members waiting: go to (kind, code), or what's wrong (said).
    public static void Word(string said, string code, NetworkBootstrap.Lobby kind, bool visible)
    {
        if (!string.IsNullOrEmpty(said)) Tell(said);
        if (PlayFabSettings.staticPlayer == null || !PlayFabSettings.staticPlayer.IsClientLoggedIn())
        {
            Debug.Log("[GillaParty] not signed in: the party can't be told where to go");
            return;
        }
        Reply word = new Reply();
        word.t = GillaModeration.ServerNowMs;
        word.refused = said ?? "";
        word.code = code ?? "";
        word.kind = (int)kind;
        word.vis = visible;
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string> { { WordKey, JsonUtility.ToJson(word) } };
        request.Permission = UserDataPermission.Public;
        PlayFabClientAPI.UpdateUserData(request,
            _ => { },
            e => Debug.LogWarning("[GillaParty] couldn't tell the party where to go: " + e.GenerateErrorReport()),
            null, null);
    }

    // Asks a player in your room to your party (one with none yet starts one, with you leading).
    public static void Invite(string id, string name)
    {
        Do("Invite", id, name, null);
    }

    public static void Answer(string leaderId, string name, bool yes)
    {
        Do("Answer", leaderId, name, yes);
    }

    public static void Leave()
    {
        Do("Leave", You, "", null);
    }

    public static void Kick(string id, string name)
    {
        Do("Kick", id, name, null);
    }

    private static void Do(string function, string id, string name, bool? yes)
    {
        if (instance == null)
        {
            Say("PARTIES AREN'T READY YET");
            return;
        }
        if (string.IsNullOrEmpty(id)) return;
        instance.Send(function, id, name, yes);
    }

    private void Send(string function, string id, string name, bool? yes)
    {
        Reply a = new Reply();
        a.name = name;
        switch (function)
        {
            case "Invite":
                if (id == You) return;
                bool far = ApeOf(id) == null;
                string farNo = far ? FarRefusal(id, name) : null;
                if (InParty && !Leading) a.refused = "ONLY YOUR LEADER CAN INVITE";
                else if (IsMember(id)) a.refused = Who(name) + " IS IN YOUR PARTY ALREADY";
                else if (InParty && now.members.Count + now.invited.Count >= MostMembers) a.refused = "YOUR PARTY IS FULL";
                else if (farNo != null) a.refused = farNo;
                else if (GillaFriends.IsBlocked(id)) a.refused = "YOU BLOCKED " + Who(name);
                else if (far)
                {
                    // a friend in another room: your presence asks them (GillaFriends), they come to your room on a yes
                    if (!InParty)
                    {
                        now.leader = You;
                        now.members.Clear();
                        now.members.Add(new Member { id = You, name = GillaName.Real, lead = true });
                        now.ended = false;
                    }
                    now.invited.RemoveAll(x => x.id == id);
                    now.invited.Add(new Ask { id = id, name = name, at = Time.unscaledTime, far = true });
                    GillaFriends.PresenceSoon();
                    a.did = "invited far";
                    Changed();
                }
                else
                {
                    if (!InParty)
                    {
                        now.leader = You;
                        now.members.Clear();
                        now.members.Add(new Member { id = You, name = GillaName.Real, lead = true });
                        now.ended = false;
                    }
                    now.invited.RemoveAll(x => x.id == id);
                    now.invited.Add(new Ask { id = id, name = name, at = Time.unscaledTime });
                    SendTo(ApeOf(id).Owner, MsgInvite, You, GillaName.Real, now.members.Count);
                    a.did = "invited";
                    Changed();
                }
                break;
            case "Answer":
                Ask ask = now.asks.Find(x => x.id == id);
                now.asks.RemoveAll(x => x.id == id);
                NetworkApe leader = ApeOf(id);
                if (ask != null && ask.far) farDone[id] = Time.unscaledTime + InviteLasts + 30f;
                if (ask != null && ask.far && leader == null)
                {
                    // a friend's invite from another room: a yes goes to their room first (FarJoin sends it there)
                    if (yes != true) a.did = "no";
                    else if (string.IsNullOrEmpty(ask.code)) a.refused = Who(name) + " IS IN A PRIVATE ROOM";
                    else
                    {
                        GillaFriends.Friend go = new GillaFriends.Friend { id = ask.id, name = ask.name, code = ask.code, kind = ask.kind, on = true, known = true };
                        farJoin = ask;
                        farJoinUntil = Time.unscaledTime + FarJoinWait;
                        GillaFriends.Join(go);
                        a.did = "going";
                    }
                }
                else if (ask == null) a.refused = "THAT INVITE RAN OUT";
                else if (leader == null) a.refused = Who(name) + " ISN'T IN YOUR ROOM ANY MORE";
                else if (yes == true)
                {
                    if (InParty) LeaveNow(false);
                    SendTo(leader.Owner, MsgAccept, You, GillaName.Real, 0);
                    busy = true;
                    busyUntil = Time.unscaledTime + AnswerWait;
                    a.did = "accepted";
                }
                else
                {
                    SendTo(leader.Owner, MsgDecline, You, GillaName.Real, 0);
                    a.did = "no";
                }
                Changed();
                break;
            case "Leave":
                if (!InParty) a.refused = "YOU'RE NOT IN A PARTY";
                else
                {
                    LeaveNow(true);
                    a.did = "left";
                }
                break;
            case "Kick":
                if (!Leading) a.refused = "ONLY YOUR LEADER CAN KICK";
                else if (!IsMember(id) || id == You) a.refused = Who(name) + " ISN'T IN YOUR PARTY";
                else
                {
                    now.members.RemoveAll(m => m.id == id);
                    NetworkApe out_ = ApeOf(id);
                    if (out_ != null) SendTo(out_.Owner, MsgKick, You, GillaName.Real, 0);
                    Bump();
                    if (!InPartyOf(now)) End();
                    a.did = "kicked";
                }
                break;
        }
        Say(Outcome(function, a, name));
    }

    // Out of your party: a leader hands it on to the next member; a member tells the leader.
    private void LeaveNow(bool say)
    {
        string me = You;
        List<Member> others = now.members.FindAll(m => m != null && m.id != me);
        if (now.leader == me && others.Count >= 2)
        {
            Member next = others[0];
            now.members = others;
            now.leader = next.id;
            foreach (Member m in now.members) m.lead = m.id == next.id;
            now.ver = now.ver + 1;
            foreach (Member m in others)
            {
                NetworkApe a = ApeOf(m.id);
                if (a != null) SendTo(a.Owner, MsgRoster, RosterIds(now), RosterNames(now), now.ver);
            }
        }
        else if (now.leader == me)
        {
            foreach (Member m in others)
            {
                NetworkApe a = ApeOf(m.id);
                if (a != null) SendTo(a.Owner, MsgEnded, me, GillaName.Real, 0);
            }
        }
        else
        {
            foreach (Member m in others)
            {
                NetworkApe a = ApeOf(m.id);
                if (a != null) SendTo(a.Owner, MsgLeave, me, GillaName.Real, now.ver);
            }
        }
        Clear();
    }

    private static void Clear()
    {
        now.leader = "";
        now.members = new List<Member>();
        now.invited.Clear();
        now.ended = true;
        if (instance != null)
        {
            instance.waiting = null;
            instance.movedFor.Clear();
            instance.notComing.Clear();
            instance.leadRoom = null;
        }
        Save();
        Changed();
    }

    private static void End()
    {
        foreach (Member m in now.members)
        {
            if (m == null || m.id == You) continue;
            NetworkApe a = ApeOf(m.id);
            if (a != null) SendTo(a.Owner, MsgEnded, You, GillaName.Real, 0);
        }
        Clear();
    }

    // The leader changed the roster: a new version, sent to everyone here.
    private static void Bump()
    {
        now.ver = now.ver + 1;
        Save();
        Changed();
        if (instance != null)
        {
            instance.movedFor.Clear();
            instance.aliveAt = 0f;
        }
    }

    private static void SendRoster(string id)
    {
        NetworkApe a = ApeOf(id);
        if (a == null) return;
        SendTo(a.Owner, MsgRoster, RosterIds(now), RosterNames(now), now.ver);
    }

    private static string RosterIds(State s)
    {
        return s.leader + "|" + string.Join(",", s.members.Select(m => m.id).ToArray());
    }

    private static string RosterNames(State s)
    {
        return string.Join("\n", s.members.Select(m => Clip(m.name, 16)).ToArray());
    }

    private static string Clip(string s, int most)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("\n", " ").Replace("|", " ").Replace(",", " ");
        return s.Length > most ? s.Substring(0, most) : s;
    }

    // A message to one player in the room (GillaFriends' go this way too).
    internal static void Message(PlayerRef target, byte kind, string a, string b, int n)
    {
        SendTo(target, kind, a, b, n);
    }

    private static void SendTo(PlayerRef target, byte kind, string a, string b, int n)
    {
        if (TestSend != null)
        {
            TestSend(target, kind, a ?? "", b ?? "", n);
            return;
        }
        NetworkApe me = NetworkApe.Local;
        if (me == null || target.IsNone) return;
        try
        {
            me.RPC_Party(target, kind, Clip2(a), Clip2(b), n);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaParty] couldn't send: " + e.Message);
        }
    }

    private static string Clip2(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        return s.Length > 240 ? s.Substring(0, 240) : s;
    }

    // A party message from the player whose ape this is (NetworkApe.RPC_Party, Got).
    public static void Got(NetworkApe from, byte kind, string a, string b, int n)
    {
        if (instance == null || from == null) return;
        string sender = from.AccountId;
        if (string.IsNullOrEmpty(sender) || GillaFriends.IsBlocked(sender)) return;
        if (kind >= GillaFriends.MsgAsk)
        {
            GillaFriends.Got(from, kind, a, b);   // friends' messages go the same way
            return;
        }
        string name = from.PlayerName;
        float t = Time.unscaledTime;
        switch (kind)
        {
            case MsgInvite:
                if (a != sender || IsMember(sender)) return;
                now.asks.RemoveAll(x => x.id == sender);
                now.asks.Add(new Ask { id = sender, name = string.IsNullOrEmpty(b) ? name : b, at = t });
                if (instance.askSeen.Add(sender + "@" + Mathf.FloorToInt(t / InviteLasts)))
                {
                    Notice("PARTY INVITE", Who(name) + " ASKS YOU TO THEIR PARTY: SEE THE COMPUTER", -1);
                }
                Changed();
                break;
            case MsgAccept:
                if (a != sender || !Leading && InParty) return;
                if (!now.invited.Exists(x => x.id == sender))
                {
                    SendTo(from.Owner, MsgEnded, You, GillaName.Real, 0);   // no invite (any more)
                    return;
                }
                now.invited.RemoveAll(x => x.id == sender);
                if (now.members.Count >= MostMembers)
                {
                    SendTo(from.Owner, MsgEnded, You, GillaName.Real, 0);
                    Say("YOUR PARTY IS FULL");
                    return;
                }
                if (!InParty)
                {
                    now.leader = You;
                    now.members.Clear();
                    now.members.Add(new Member { id = You, name = GillaName.Real, lead = true });
                }
                now.members.RemoveAll(m => m.id == sender);
                now.members.Add(new Member { id = sender, name = Clip(name, 16), lead = false });
                now.ended = false;
                Bump();
                Notice("PARTY", Who(name) + " JOINED YOUR PARTY", -1);
                break;
            case MsgDecline:
                if (now.invited.RemoveAll(x => x.id == sender) > 0)
                {
                    Say(Who(name) + " SAID NO");
                    if (now.members.Count < 2) Clear();
                    Changed();
                }
                break;
            case MsgRoster:
                TakeRoster(from, sender, a, b, n);
                break;
            case MsgLeave:
                if (!IsMember(sender) || sender == You) return;
                if (Leading)
                {
                    now.members.RemoveAll(m => m.id == sender);
                    Bump();
                    Notice("PARTY", Who(name) + " LEFT YOUR PARTY", -1);
                    if (!InPartyOf(now)) End();
                }
                break;
            case MsgKick:
            case MsgEnded:
                if (InParty && now.leader == sender)
                {
                    Clear();
                    Notice("PARTY", kind == MsgKick ? Who(name) + " TOOK YOU OUT OF THE PARTY" : "THE PARTY IS OVER", -1);
                }
                if (instance.busy)
                {
                    instance.busy = false;
                    Say("THAT INVITE RAN OUT");
                }
                break;
            case MsgGo:
            case MsgStandBy:
                if (!InParty || now.leader != sender || Leading) return;
                int k;
                if (!int.TryParse(b, out k)) k = 0;
                NetworkBootstrap.Lobby lobby = (NetworkBootstrap.Lobby)Mathf.Clamp(k, 0, 3);
                if (string.IsNullOrEmpty(a)) return;
                if (kind == MsgGo)
                {
                    instance.Move(lobby, a, n == 1, sender);
                }
                else
                {
                    instance.waiting = new Waiting { leader = sender, kind = lobby, code = a, since = GillaModeration.ServerNowMs, until = t + WordWait };
                    instance.nextLook = t + WordEvery;
                    instance.followedAt = t;
                    Say(LeaderName + " IS LOOKING AT " + NetworkBootstrap.Said(a, lobby) + ": WAIT HERE");
                    Notice("PARTY", "WAIT: " + LeaderName + " IS LOOKING AT A ROOM FOR YOU ALL", -1);
                }
                break;
        }
    }

    // The leader's roster ("leader|id,id..." and the names): yours if you're on it.
    private static void TakeRoster(NetworkApe from, string sender, string ids, string names, int ver)
    {
        if (string.IsNullOrEmpty(ids)) return;
        string[] halves = ids.Split(new[] { '|' }, 2);
        if (halves.Length < 2) return;
        string leader = halves[0];
        string[] list = halves[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        string[] nameList = (names ?? "").Split('\n');
        bool fromLeader = sender == leader || (InParty && sender == now.leader);
        if (!fromLeader || list.Length > MostMembers || !list.Contains(leader)) return;
        bool mine = list.Contains(You);
        bool sameParty = InParty && (now.leader == leader || now.leader == sender);
        if (!mine)
        {
            if (sameParty)
            {
                Clear();
                Notice("PARTY", "YOU'RE NOT IN " + Who(from.PlayerName) + "'S PARTY ANY MORE", -1);
            }
            else if (from != null)
            {
                SendTo(from.Owner, MsgLeave, You, GillaName.Real, ver);   // not your party (any more): say so
            }
            return;
        }
        if (InParty && !sameParty)
        {
            if (instance != null && !instance.busy)
            {
                // you're in another party: it's that one or this, and you didn't ask for this one
                SendTo(from.Owner, MsgLeave, You, GillaName.Real, ver);
                return;
            }
        }
        if (sameParty && ver < now.ver && now.leader == leader) return;   // older
        State s = new State();
        s.leader = leader;
        s.ver = ver;
        for (int i = 0; i < list.Length; i++)
        {
            string nm = i < nameList.Length ? nameList[i] : "";
            s.members.Add(new Member { id = list[i], name = nm, lead = list[i] == leader });
        }
        s.asks = now.asks;
        Take(s);
        if (instance != null && instance.busy)
        {
            instance.busy = false;
            Say("YOU'RE IN " + Who(from.PlayerName) + "'S PARTY");
        }
    }

    private static void Take(State s)
    {
        string before = Sig(now);
        s.invited = s.leader == You ? now.invited : new List<Ask>();
        if (s.asks == null) s.asks = new List<Ask>();
        if (s.at == null) s.at = new Where();
        s.ended = false;
        now = s;
        if (Sig(now) != before)
        {
            Save();
            Changed();
        }
    }

    // What the party is (who leads, who's in it, which version), to see whether it changed.
    private static string Sig(State s)
    {
        if (s == null || s.members == null) return "";
        return s.leader + "#" + s.ver + ":" + string.Join(",", s.members.Where(m => m != null).Select(m => m.id + "=" + m.name).ToArray());
    }

    // Something changed between you and them: tell them soon.
    private static void Nudge(string id)
    {
        if (instance == null || string.IsNullOrEmpty(id)) return;
        instance.movedFor.Remove(id);
        instance.aliveAt = Mathf.Min(instance.aliveAt, Time.unscaledTime + 0.5f);
    }

    private static void Say(string what)
    {
        Said = what ?? "";
        SaidAt = Time.unscaledTime;
        Version = Version + 1;
    }

    // Said, and shown in a toast.
    public static void Tell(string what)
    {
        if (string.IsNullOrEmpty(what)) return;
        Say(what);
        Notice("PARTY", what, -1);
    }

    private static void Notice(string title, string line, int hand)
    {
        if (hand < 0)
        {
            hand = Camera.main != null ? GillaToast.NearerHand(Camera.main.transform.position + Camera.main.transform.forward) : 1;
        }
        GillaToast.Show(hand, title, line, false);
    }

    private static string Outcome(string function, Reply a, string name)
    {
        if (!string.IsNullOrEmpty(a.refused)) return a.refused.ToUpperInvariant();
        string who = Who(string.IsNullOrEmpty(a.name) ? name : a.name);
        switch (function)
        {
            case "Invite": return a.did == "invited far" ? "ASKED " + who + ": THEY'LL SEE IT SOON" : "ASKED " + who + " TO YOUR PARTY";
            case "Answer": return a.did == "no" ? "SAID NO TO " + who : (a.did == "going" ? "GOING TO " + who + "'S ROOM..." : "JOINING " + who + "'S PARTY...");
            case "Leave": return "YOU LEFT THE PARTY";
            case "Kick": return "TOOK " + who + " OUT OF THE PARTY";
        }
        return "DONE";
    }

    // For screens to show something in the editor without anyone else.
    public static void TakeForTest(State s)
    {
        Preview = s;
        Version = Version + 1;
    }

    // Who of your party stayed behind on the last move (not next to the computer).
    public static int LeftBehind { get { return instance != null ? instance.notComing.Count : 0; } }
}
