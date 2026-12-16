// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Friends, the user's own design with the shipped build's names (the build kept friends on its own
// server; this needs none):
//  - Your friends are your PlayFab friends list (Client API GetFriendsList / AddFriend / RemoveFriend,
//    by PlayFab player id): read now and then (often while a friends screen is watched), kept between
//    looks, with backoff (GillaBackoff) when PlayFab doesn't answer or says it's asked too often.
//  - Asking someone in your room goes to them as a message in the room (NetworkApe.RPC_Party: their
//    ape's PlayFab id, NetworkApe.AccountId); they say yes (both add each other) or no. Someone not in
//    your room (the leaderboard) is added at once, one way. Asks both ways and the news (asked, said yes,
//    said no, removed) are kept on the headset.
//  - Where you are, for your friends: your PlayFab user data "Gilla.Presence" (public): the room's
//    session name and code when it's a public room (a private room only says it's private), its lobby,
//    players and a time; refreshed while you play, empty when you appear offline. Friends' presence is
//    read one friend at a time (GetUserData with their id), each at most every minute. Older than ten
//    minutes: offline.
//  - "Join" goes to a friend's public room through NetworkBootstrap (it has to still be there).
//  - Blocked people stay on the headset only.
//  - A party invite to a friend in another room rides on your presence too ("ask": the PlayFab ids you've
//    asked, GillaParty.FarAsks, only while you're in a public room); a friend who reads it and finds their
//    own id gets the invite (GillaParty.FarAsk), and a yes takes them to your room first.
// Names sent to PlayFab are your real one (GillaName.Real), never a disguise.
using System;
using System.Collections.Generic;
using System.Globalization;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class GillaFriends : MonoBehaviour
{
    private const float LookWatched = 30f;
    private const float LookIdle = 300f;
    private const float WatchedFor = 30f;
    private const float PresenceEvery = 20f;
    private const float PresenceKeep = 240f;          // written again at least this often while you play
    private const long PresenceStale = 600000L;       // ms: older than this, offline
    private const float ReadGapWatched = 2f;
    private const float ReadGapIdle = 15f;
    private const float ReadFresh = 60f;
    private const float JoinGiveUp = 30f;
    private const int MostNews = 20;
    private const string BlockedKey = "Gilla.Friends.Blocked";
    private const string OfflineKey = "Gilla.Friends.Offline";
    private const string SeenKey = "Gilla.Friends.Seen";
    private const string KeptKey = "Gilla.Friends.Kept";
    public const string PresenceKey = "Gilla.Presence";

    // Friend messages in the room (through GillaParty's message, NetworkApe.RPC_Party).
    public const byte MsgAsk = 20;
    public const byte MsgYes = 21;
    public const byte MsgNo = 22;
    public const byte MsgGone = 23;

    private static GillaFriends instance;
    private static List<Person> blocked;
    private static State now = new State();
    public static State Preview;

    public static State Now { get { return Preview ?? now; } }
    public static bool Heard { get; private set; }
    public static string Problem { get; private set; } = "";
    public static string Said { get; private set; } = "";
    public static float SaidAt { get; private set; } = -999f;
    public static bool Busy { get { return instance != null && (instance.busy || instance.waiting != null); } }
    public static bool Joining { get { return instance != null && instance.joining != null; } }
    public static int Looks { get; private set; }
    public static string LastNotice { get; private set; } = "";

    private bool busy;
    private string waiting;
    private float nextLook;
    private float lastLookAt = -999f;
    private float watchedAt = -999f;
    private bool wasWatched;
    private int lookFails;
    private float nextPresence;
    private float presenceAgainAt;
    private float presenceSaidAt = -999f;
    private string presenceSaid;
    private int presenceFails;
    private string nameSaid;
    private float nameAgainAt;
    private float nextRead;
    private int readAt;
    private bool reading;
    private readonly Dictionary<string, float> readWhen = new Dictionary<string, float>();
    private Friend joining;
    private NetworkBootstrap.Lobby fromKind;
    private string fromCode;
    private float joinAsked;
    private readonly HashSet<string> partyAskSeen = new HashSet<string>();

    [Serializable]
    public class Person
    {
        public string id;
        public string name;
    }

    [Serializable]
    public class Friend
    {
        public string id;
        public string name;
        public string code;
        public bool on;
        public bool known;
        public int kind;
        public int players;
        public int most;
        [NonSerialized] public string session;
        [NonSerialized] public bool open;
    }

    [Serializable]
    public class News
    {
        public long t;
        public string k;   // ask, yes, no, removed, added
        public string id;
        public string n;
    }

    [Serializable]
    public class State
    {
        public List<Friend> friends = new List<Friend>();
        public List<Person> asking = new List<Person>();   // asking you
        public List<Person> asked = new List<Person>();    // you asked
        public List<Person> blocked = new List<Person>();
        public List<News> inbox = new List<News>();
        public int page;
        public int pages = 1;
        public long now;
        public string refused;
    }

    private class Reply
    {
        public string did;
        public string name;
        public string refused;
    }

    // Where you are, as published.
    [Serializable]
    private class Place
    {
        public string s;
        public string code;
        public int kind;
        public bool pub;
        public int players;
        public int most;
        public long t;
        public string ask;   // party invites to friends in other rooms (PlayFab ids, commas between)
    }

    [Serializable]
    private class KeptBlocked
    {
        public List<Person> people = new List<Person>();
    }

    // What's kept on the headset besides the blocked: asks both ways and the news.
    [Serializable]
    private class Kept
    {
        public List<Person> asking = new List<Person>();
        public List<Person> asked = new List<Person>();
        public List<News> inbox = new List<News>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        blocked = null;
        now = new State();
        Preview = null;
        Heard = false;
        Problem = "";
        Said = "";
        SaidAt = -999f;
        Looks = 0;
        LastNotice = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GillaFriends");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaFriends>();
        LoadBlocked();
        LoadKept();
    }

    private static void LoadBlocked()
    {
        if (blocked != null) return;
        blocked = new List<Person>();
        string json = PlayerPrefs.GetString(BlockedKey, "");
        if (json.Length == 0) return;
        try
        {
            KeptBlocked kept = JsonUtility.FromJson<KeptBlocked>(json);
            if (kept != null && kept.people != null) blocked.AddRange(kept.people.FindAll(p => p != null && !string.IsNullOrEmpty(p.id)));
        }
        catch (Exception)
        {
        }
        now.blocked = new List<Person>(blocked);
    }

    private static void SaveBlocked()
    {
        LoadBlocked();
        KeptBlocked kept = new KeptBlocked();
        kept.people = blocked;
        PlayerPrefs.SetString(BlockedKey, JsonUtility.ToJson(kept));
        PlayerPrefs.Save();
        now.blocked = new List<Person>(blocked);
    }

    private static void LoadKept()
    {
        string json = PlayerPrefs.GetString(KeptKey, "");
        if (json.Length == 0) return;
        try
        {
            Kept kept = JsonUtility.FromJson<Kept>(json);
            if (kept == null) return;
            if (kept.asking != null) now.asking = kept.asking.FindAll(p => p != null && !string.IsNullOrEmpty(p.id));
            if (kept.asked != null) now.asked = kept.asked.FindAll(p => p != null && !string.IsNullOrEmpty(p.id));
            if (kept.inbox != null) now.inbox = kept.inbox.FindAll(n => n != null);
        }
        catch (Exception)
        {
        }
    }

    private static void SaveKept()
    {
        Kept kept = new Kept();
        kept.asking = now.asking;
        kept.asked = now.asked;
        kept.inbox = now.inbox;
        PlayerPrefs.SetString(KeptKey, JsonUtility.ToJson(kept));
        PlayerPrefs.Save();
    }

    public static bool IsBlocked(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        LoadBlocked();
        return blocked.Exists(p => p.id == id);
    }

    public static bool IsFriend(string id)
    {
        return !string.IsNullOrEmpty(id) && Now.friends != null && Now.friends.Exists(f => f != null && f.id == id);
    }

    public static bool AsksYou(string id)
    {
        return !string.IsNullOrEmpty(id) && Now.asking != null && Now.asking.Exists(p => p != null && p.id == id);
    }

    public static bool YouAsked(string id)
    {
        return !string.IsNullOrEmpty(id) && Now.asked != null && Now.asked.Exists(p => p != null && p.id == id);
    }

    // Appear offline: your presence says nothing.
    public static bool Offline
    {
        get { return PlayerPrefs.GetInt(OfflineKey, 0) == 1; }
        set
        {
            PlayerPrefs.SetInt(OfflineKey, value ? 1 : 0);
            PlayerPrefs.Save();
            if (instance != null)
            {
                instance.nextPresence = 0f;
                instance.presenceAgainAt = 0f;
            }
        }
    }

    // News newer than what you last looked at.
    public static int Unseen
    {
        get
        {
            List<News> inbox = Now.inbox;
            if (inbox == null) return 0;
            long seen = Seen;
            int n = 0;
            for (int i = 0; i < inbox.Count; i++) if (inbox[i] != null && inbox[i].t > seen) n++;
            return n;
        }
    }

    private static long Seen
    {
        get
        {
            long v;
            return long.TryParse(PlayerPrefs.GetString(SeenKey, "0"), out v) ? v : 0L;
        }
    }

    public static void MarkSeen()
    {
        long latest = Seen;
        List<News> inbox = Now.inbox;
        if (inbox != null) for (int i = 0; i < inbox.Count; i++) if (inbox[i] != null && inbox[i].t > latest) latest = inbox[i].t;
        PlayerPrefs.SetString(SeenKey, latest.ToString());
        PlayerPrefs.Save();
    }

    public static string Line(News news)
    {
        if (news == null) return "";
        string who = string.IsNullOrEmpty(news.n) ? "SOMEONE" : news.n.ToUpperInvariant();
        switch (news.k)
        {
            case "ask": return who + " WANTS TO BE FRIENDS";
            case "yes": return who + " IS NOW YOUR FRIEND";
            case "no": return who + " SAID NO";
            case "removed": return who + " ISN'T YOUR FRIEND ANY MORE";
            case "added": return "YOU ADDED " + who;
            default: return who;
        }
    }

    public static string Where(Friend f)
    {
        if (f == null || !f.on) return "OFFLINE";
        if (!f.known) return "ONLINE";
        if (string.IsNullOrEmpty(f.code)) return "IN A PRIVATE ROOM (" + NetworkBootstrap.LabelOf(KindOf(f.kind)) + ")";
        string room = "IN " + f.code.ToUpperInvariant() + " (" + NetworkBootstrap.LabelOf(KindOf(f.kind));
        if (f.most > 0) room += ", " + f.players + "/" + f.most;
        return room + ")";
    }

    private static NetworkBootstrap.Lobby KindOf(int kind)
    {
        if (kind < 0 || kind > (int)NetworkBootstrap.Lobby.Sandbox) return NetworkBootstrap.Lobby.Regular;
        return (NetworkBootstrap.Lobby)kind;
    }

    private static void Say(string what)
    {
        Said = what ?? "";
        SaidAt = Time.unscaledTime;
    }

    // A friends screen is showing: look often (and now, if it's been a while).
    public static void Watched()
    {
        if (instance == null) return;
        float t = Time.unscaledTime;
        instance.watchedAt = t;
        if (!instance.wasWatched && t - instance.lastLookAt > LookWatched) instance.nextLook = Mathf.Min(instance.nextLook, t);
        instance.wasWatched = true;
    }

    public static void Refresh()
    {
        if (instance == null) return;
        instance.nextLook = Mathf.Min(instance.nextLook, Time.unscaledTime + 1f);
        instance.readWhen.Clear();
    }

    private static bool SignedIn
    {
        get { return PlayFabSettings.staticPlayer != null && PlayFabSettings.staticPlayer.IsClientLoggedIn(); }
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (wasWatched && t - watchedAt > WatchedFor) wasWatched = false;
        if (joining != null) Joins(t);
        if (!SignedIn) return;
        if (!busy && t >= nextLook) Look(!wasWatched);
        if (nameSaid != GillaName.Real && t >= nameAgainAt) SaveName();
        Presence(t);
        ReadPresence(t);
    }

    // The friends list (PlayFab's).
    private void Look(bool quick)
    {
        busy = true;
        lastLookAt = Time.unscaledTime;
        GetFriendsListRequest request = new GetFriendsListRequest();
        request.ExternalPlatformFriends = ExternalFriendSources.None;
        PlayFabClientAPI.GetFriendsList(request,
            result =>
            {
                busy = false;
                Looks = Looks + 1;
                lookFails = 0;
                State s = new State();
                if (result.Friends != null)
                {
                    foreach (FriendInfo f in result.Friends)
                    {
                        if (f == null || string.IsNullOrEmpty(f.FriendPlayFabId)) continue;
                        s.friends.Add(new Friend { id = f.FriendPlayFabId, name = !string.IsNullOrEmpty(f.TitleDisplayName) ? f.TitleDisplayName : f.Username ?? "" });
                    }
                }
                Take(s, quick);
                nextLook = Time.unscaledTime + GillaBackoff.Spread(wasWatched ? LookWatched : LookIdle, 0.2f);
            },
            error =>
            {
                busy = false;
                lookFails++;
                if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) GillaModeration.Hammered();
                Problem = "COULDN'T READ YOUR FRIENDS";
                nextLook = Time.unscaledTime + GillaBackoff.Retry(lookFails, 30f, 900f);
                if (lookFails == 1) Debug.LogWarning("[GillaFriends] couldn't read your friends: " + error.GenerateErrorReport());
            },
            null, null);
    }

    // A fresh friends list: what's known of where they are carries over.
    private void Take(State s, bool quick)
    {
        Dictionary<string, Friend> was = new Dictionary<string, Friend>();
        foreach (Friend f in now.friends) if (f != null && !string.IsNullOrEmpty(f.id)) was[f.id] = f;
        foreach (Friend f in s.friends)
        {
            Friend old;
            if (!was.TryGetValue(f.id, out old)) continue;
            f.on = old.on;
            f.known = old.known;
            f.code = old.code;
            f.kind = old.kind;
            f.players = old.players;
            f.most = old.most;
            f.session = old.session;
            if (string.IsNullOrEmpty(f.name)) f.name = old.name;
        }
        now.friends = s.friends;
        now.friends.RemoveAll(f => IsBlocked(f.id));
        // asks that came true
        int before = now.asking.Count + now.asked.Count;
        now.asked.RemoveAll(p => p == null || IsFriend(p.id));
        if (now.asking.Count + now.asked.Count != before) SaveKept();
        now.blocked = new List<Person>(blocked ?? new List<Person>());
        now.now = GillaModeration.ServerNowMs;
        now.refused = "";
        Heard = true;
        Problem = "";
    }

    private void SaveName()
    {
        string name = GillaName.Real;
        nameSaid = name;
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string> { { "Name", name } };
        request.Permission = UserDataPermission.Public;
        PlayFabClientAPI.UpdateUserData(request,
            _ => { },
            SaveName_b__88_1,
            null, null);
    }

    private void SaveName_b__88_1(PlayFabError error)
    {
        nameSaid = null;
        nameAgainAt = Time.unscaledTime + GillaBackoff.Spread(300f, 0.2f);
    }

    // Where you are, for your friends: written when it changes (at most every 20 s), and now and then anyway.
    private void Presence(float t)
    {
        if (t < nextPresence || t < presenceAgainAt) return;
        nextPresence = t + PresenceEvery;
        string said = "";
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (!Offline && boot != null && boot.Runner != null && boot.Runner.IsRunning && !boot.Joining)
        {
            Place p = new Place();
            bool pub = boot.IsPublicRoom;
            p.pub = pub;
            p.s = pub ? boot.RoomName : "";
            p.code = pub ? boot.RoomCode : "";
            p.kind = (int)boot.Kind;
            p.players = boot.PlayerCount;
            p.most = NetworkBootstrap.PlacesIn(boot.Runner.SessionInfo);
            p.ask = pub ? GillaParty.FarAsks : "";
            said = JsonUtility.ToJson(p);
        }
        bool same = said == presenceSaid;
        if (same && (said.Length == 0 || t - presenceSaidAt < PresenceKeep)) return;
        string sending = said;
        if (sending.Length > 0)
        {
            Place stamped = JsonUtility.FromJson<Place>(sending);
            stamped.t = GillaModeration.ServerNowMs;
            sending = JsonUtility.ToJson(stamped);
        }
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string> { { PresenceKey, sending } };
        request.Permission = UserDataPermission.Public;
        PlayFabClientAPI.UpdateUserData(request,
            _ =>
            {
                presenceSaid = said;
                presenceSaidAt = Time.unscaledTime;
                presenceFails = 0;
            },
            error =>
            {
                presenceFails++;
                if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded) GillaModeration.Hammered();
                presenceAgainAt = Time.unscaledTime + GillaBackoff.Retry(presenceFails, 20f, 600f);
            },
            null, null);
    }

    // Your presence is written again at the next look (a party invite to a friend in another room was made).
    public static void PresenceSoon()
    {
        if (instance != null) instance.nextPresence = 0f;
    }

    // The friend with this PlayFab id (null: not a friend).
    public static Friend FriendOf(string id)
    {
        if (string.IsNullOrEmpty(id) || Now.friends == null) return null;
        return Now.friends.Find(f => f != null && f.id == id);
    }

    // Friends' presence, one at a time, each at most every minute (the ones online first, so a party
    // invite from one of them is seen soon).
    private void ReadPresence(float t)
    {
        if (reading || t < nextRead || now.friends.Count == 0) return;
        nextRead = t + (wasWatched ? ReadGapWatched : ReadGapIdle);
        Friend f = null;
        for (int i = 0; i < now.friends.Count; i++)
        {
            Friend c = now.friends[(readAt + 1 + i) % now.friends.Count];
            float when;
            if (c == null || !c.on || string.IsNullOrEmpty(c.id)) continue;
            if (readWhen.TryGetValue(c.id, out when) && t - when < ReadFresh) continue;
            f = c;
            break;
        }
        for (int i = 0; f == null && i < now.friends.Count; i++)
        {
            readAt = (readAt + 1) % now.friends.Count;
            Friend c = now.friends[readAt];
            float when;
            if (c == null || string.IsNullOrEmpty(c.id)) continue;
            if (readWhen.TryGetValue(c.id, out when) && t - when < ReadFresh) continue;
            f = c;
            break;
        }
        if (f == null) return;
        readWhen[f.id] = t;
        reading = true;
        string id = f.id;
        GetUserDataRequest request = new GetUserDataRequest();
        request.PlayFabId = id;
        request.Keys = new List<string> { PresenceKey };
        PlayFabClientAPI.GetUserData(request,
            result =>
            {
                reading = false;
                Friend there = now.friends.Find(x => x != null && x.id == id);
                if (there == null) return;
                TakePlace(there, GillaModeration.ValueOf(result, PresenceKey));
            },
            error =>
            {
                reading = false;
                if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded)
                {
                    GillaModeration.Hammered();
                    nextRead = Time.unscaledTime + 60f;
                }
            },
            null, null);
    }

    private static void TakePlace(Friend f, string json)
    {
        f.on = false;
        f.known = false;
        f.code = "";
        f.session = "";
        if (string.IsNullOrEmpty(json)) return;
        Place p = null;
        try { p = JsonUtility.FromJson<Place>(json); } catch (Exception) { }
        if (p == null || p.t <= 0 || GillaModeration.ServerNowMs - p.t > PresenceStale) return;
        f.on = true;
        f.known = true;
        f.kind = p.kind;
        f.players = p.players;
        f.most = p.most;
        f.code = p.pub ? (p.code ?? "") : "";
        f.session = p.pub ? (p.s ?? "") : "";
        f.open = p.most <= 0 || p.players < p.most;
        if (!string.IsNullOrEmpty(p.ask) && Array.IndexOf(p.ask.Split(','), GillaParty.You) >= 0)
        {
            GillaParty.FarAsk(f.id, f.name, f.code, f.kind);
        }
    }

    // Asks to be friends: someone in your room is asked (they say yes or no); anyone else is added at once.
    public static void Ask(string id, string name) { Do("FriendAsk", id, name, null); }
    public static void Answer(string id, string name, bool yes) { Do("FriendAnswer", id, name, yes); }
    public static void Cancel(string id, string name) { Do("FriendCancel", id, name, null); }
    public static void Remove(string id, string name) { Do("FriendRemove", id, name, null); }

    public static void Block(string id, string name)
    {
        if (string.IsNullOrEmpty(id)) return;
        LoadBlocked();
        if (!blocked.Exists(p => p.id == id))
        {
            blocked.Add(new Person { id = id, name = name });
            SaveBlocked();
        }
        Do("FriendBlock", id, name, null);
    }

    public static void Unblock(string id, string name)
    {
        if (string.IsNullOrEmpty(id)) return;
        LoadBlocked();
        if (blocked.RemoveAll(p => p.id == id) > 0) SaveBlocked();
        Do("FriendUnblock", id, name, null);
    }

    private static void Do(string function, string id, string name, bool? yes)
    {
        if (string.IsNullOrEmpty(id) || id == NetworkBootstrap.PlayerId) return;
        if (instance == null)
        {
            Say("FRIENDS AREN'T READY YET");
            return;
        }
        if (function == "FriendBlock" || function == "FriendUnblock")
        {
            if (function == "FriendBlock" && IsFriend(id)) instance.Send("FriendRemove", id, name, null);
            Say(function == "FriendBlock" ? "BLOCKED " + Who(name) : "UNBLOCKED " + Who(name));
            return;
        }
        if (!SignedIn)
        {
            Say("NOT SIGNED IN");
            return;
        }
        if (instance.waiting != null)
        {
            Say("WAIT A MOMENT");
            return;
        }
        instance.Send(function, id, name, yes);
    }

    private static string Who(string name)
    {
        return string.IsNullOrEmpty(name) ? "THEM" : name.ToUpperInvariant();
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

    private void Send(string function, string id, string name, bool? yes)
    {
        NetworkApe ape = ApeOf(id);
        switch (function)
        {
            case "FriendAsk":
                if (IsFriend(id))
                {
                    Say(Who(name) + " IS YOUR FRIEND ALREADY");
                    return;
                }
                if (IsBlocked(id))
                {
                    Say("YOU BLOCKED " + Who(name));
                    return;
                }
                if (AsksYou(id))
                {
                    Send("FriendAnswer", id, name, true);
                    return;
                }
                if (ape != null)
                {
                    GillaParty.Message(ape.Owner, MsgAsk, NetworkBootstrap.PlayerId, GillaName.Real, 0);
                    now.asked.RemoveAll(p => p.id == id);
                    now.asked.Add(new Person { id = id, name = name });
                    SaveKept();
                    Say("ASKED " + Who(name));
                    return;
                }
                Add(id, name, "added");
                return;
            case "FriendAnswer":
                now.asking.RemoveAll(p => p.id == id);
                SaveKept();
                if (yes == true)
                {
                    if (ape != null) GillaParty.Message(ape.Owner, MsgYes, NetworkBootstrap.PlayerId, GillaName.Real, 0);
                    Add(id, name, "yes");
                }
                else
                {
                    if (ape != null) GillaParty.Message(ape.Owner, MsgNo, NetworkBootstrap.PlayerId, GillaName.Real, 0);
                    Say("SAID NO TO " + Who(name));
                }
                return;
            case "FriendCancel":
                now.asked.RemoveAll(p => p.id == id);
                SaveKept();
                Say("TOOK BACK THE ASK TO " + Who(name));
                return;
            case "FriendRemove":
                waiting = function;
                PlayFabClientAPI.RemoveFriend(new RemoveFriendRequest { FriendPlayFabId = id },
                    _ =>
                    {
                        waiting = null;
                        now.friends.RemoveAll(f => f != null && f.id == id);
                        if (ape != null) GillaParty.Message(ape.Owner, MsgGone, NetworkBootstrap.PlayerId, GillaName.Real, 0);
                        Say(Outcome(function, new Reply { did = "removed", name = name }, name));
                        Nudge(id);
                    },
                    error =>
                    {
                        waiting = null;
                        Say(Failed(error));
                    },
                    null, null);
                return;
        }
    }

    // Onto your PlayFab friends list.
    private void Add(string id, string name, string news)
    {
        waiting = "FriendAdd";
        PlayFabClientAPI.AddFriend(new AddFriendRequest { FriendPlayFabId = id },
            _ =>
            {
                waiting = null;
                Added(id, name, news);
            },
            error =>
            {
                waiting = null;
                string report = error.ErrorMessage ?? "";
                if (report.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Added(id, name, news);
                    return;
                }
                Say(Failed(error));
            },
            null, null);
    }

    private void Added(string id, string name, string news)
    {
        if (!IsFriend(id)) now.friends.Add(new Friend { id = id, name = name ?? "" });
        now.asked.RemoveAll(p => p.id == id);
        AddNews(news, id, name);
        SaveKept();
        Say((news == "added" ? "ADDED " : "NOW FRIENDS WITH ") + Who(name));
        Nudge(id);
    }

    private static string Failed(PlayFabError error)
    {
        if (error.Error == PlayFabErrorCode.APIClientRequestRateLimitExceeded)
        {
            GillaModeration.Hammered();
            return "TOO MANY TRIES: WAIT A MOMENT";
        }
        if (error.Error == PlayFabErrorCode.AccountNotFound) return "NO SUCH PLAYER";
        return "THE SERVER DIDN'T ANSWER";
    }

    private static void AddNews(string kind, string id, string name)
    {
        now.inbox.Insert(0, new News { t = GillaModeration.ServerNowMs, k = kind, id = id, n = name });
        if (now.inbox.Count > MostNews) now.inbox.RemoveRange(MostNews, now.inbox.Count - MostNews);
    }

    // A friend message from the player whose ape this is.
    public static void Got(NetworkApe from, byte kind, string a, string b)
    {
        if (instance == null || from == null) return;
        string id = from.AccountId;
        if (string.IsNullOrEmpty(id) || a != id || IsBlocked(id)) return;
        string name = string.IsNullOrEmpty(b) ? from.PlayerName : b;
        if (name.Length > 24) name = name.Substring(0, 24);
        switch (kind)
        {
            case MsgAsk:
                if (IsFriend(id) && YouAsked(id)) return;
                if (YouAsked(id))
                {
                    instance.Send("FriendAnswer", id, name, true);   // both asked: friends
                    return;
                }
                now.asking.RemoveAll(p => p.id == id);
                now.asking.Add(new Person { id = id, name = name });
                AddNews("ask", id, name);
                SaveKept();
                if (instance.partyAskSeen.Add(id)) Notice("FRIEND REQUEST", name.ToUpperInvariant() + " WANTS TO BE FRIENDS");
                break;
            case MsgYes:
                if (!YouAsked(id)) return;
                instance.Add(id, name, "yes");
                Notice("NEW FRIEND", name.ToUpperInvariant() + " SAID YES");
                break;
            case MsgNo:
                if (now.asked.RemoveAll(p => p.id == id) == 0) return;
                AddNews("no", id, name);
                SaveKept();
                break;
            case MsgGone:
                AddNews("removed", id, name);
                now.asking.RemoveAll(p => p.id == id);
                SaveKept();
                break;
        }
    }

    // Something changed between you and them: look again soon.
    private static void Nudge(string id)
    {
        if (instance == null) return;
        instance.nextLook = Mathf.Min(instance.nextLook, Time.unscaledTime + 3f);
        if (!string.IsNullOrEmpty(id)) instance.readWhen.Remove(id);
    }

    private static void Notice(string title, string line)
    {
        LastNotice = title + ": " + line;
        GillaToast.Show(1, title, line, false);
    }

    // For screens to show something in the editor without a server.
    public static void TakeForTest(State s)
    {
        Preview = s;
    }

    private static string Outcome(string function, Reply a, string name)
    {
        if (!string.IsNullOrEmpty(a.refused)) return a.refused.ToUpperInvariant();
        string who = Who(string.IsNullOrEmpty(a.name) ? name : a.name);
        switch (function)
        {
            case "FriendAsk": return a.did == "friends" ? "NOW FRIENDS WITH " + who : "ASKED " + who;
            case "FriendAnswer": return a.did == "no" ? "SAID NO TO " + who : "NOW FRIENDS WITH " + who;
            case "FriendCancel": return "TOOK BACK THE ASK TO " + who;
            case "FriendRemove": return "REMOVED " + who;
            case "FriendBlock": return "BLOCKED " + who;
            case "FriendUnblock": return "UNBLOCKED " + who;
            default: return "DONE";
        }
    }

    // Goes to the friend's room (a public room of theirs), and says how it went.
    public static void Join(Friend f)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (instance == null || boot == null || f == null) return;
        if (!f.on)
        {
            Say(Who(f.name) + " IS OFFLINE");
            return;
        }
        if (string.IsNullOrEmpty(f.code))
        {
            Say(f.known ? Who(f.name) + " IS IN A PRIVATE ROOM" : "CAN'T SEE WHERE " + Who(f.name) + " IS");
            return;
        }
        if (string.Equals(boot.RoomCode, f.code, StringComparison.OrdinalIgnoreCase))
        {
            Say("YOU'RE IN THEIR ROOM ALREADY");
            return;
        }
        if (f.most > 0 && f.players >= f.most)
        {
            Say("THEIR ROOM IS FULL");
            return;
        }
        if (!GillaSandbox.MayLeave(true))
        {
            return;   // out of the Sandbox only as a normal ape
        }
        instance.joining = f;
        instance.fromKind = boot.Kind;
        instance.fromCode = boot.RoomLabel;
        instance.joinAsked = Time.unscaledTime;
        Say("GOING TO " + f.code.ToUpperInvariant());
        boot.JoinSession(KindOf(f.kind), f.code.ToUpperInvariant(), true, true);
    }

    private void Joins(float t)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null)
        {
            joining = null;
            return;
        }
        if (!boot.Joining && string.Equals(boot.RoomCode, joining.code, StringComparison.OrdinalIgnoreCase))
        {
            Say("JOINED " + Who(joining.name));
            joining = null;
            return;
        }
        if (t - joinAsked > JoinGiveUp || (!boot.Joining && t - joinAsked > 3f && (boot.RoomLabel == "ROOM FULL" || boot.RoomLabel == "OFFLINE" || (boot.Runner != null && boot.Runner.IsRunning))))
        {
            Say(boot.RoomLabel == "ROOM FULL" ? "THEIR ROOM IS FULL" : "COULDN'T GET TO " + joining.code.ToUpperInvariant());
            joining = null;
        }
    }
}
