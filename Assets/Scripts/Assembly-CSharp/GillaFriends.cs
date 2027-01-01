// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build. The build's friends live on the game's server (CloudScript through
// GillaCloud.FlushBoundsRipple):
//  - "FriendsState" is read now and then (every ~20 s while a friends board is watched, ~2 min otherwise,
//    a page at a time) and gives your friends (with where they are), who asks you, who you asked, who
//    you blocked and your news. New asks and yeses are told in toasts.
//  - "FriendAsk" / "FriendAnswer" / "FriendCancel" / "FriendRemove" / "FriendBlock" / "FriendUnblock"
//    change it; one at a time, the rest wait. Who you blocked is kept on the headset too
//    (PlayerPrefs "Gilla.Friends.Blocked") so they're muted before the server's answered.
//  - Your name ("Name") and where you are ("Presence": lobby kind, code, players, places, offline,
//    time) go in your PlayFab user data for the server to read.
//  - Join(f) takes you to a friend's lobby (NetworkBootstrap.JoinLobby); a join that doesn't get there
//    takes you back where you were.
// OWNER: no sign-in (kept off on purpose) — the friends lists are on the cloud and read only when signed
// in, but joining a friend's lobby (Join / Joins) never asks for a sign-in.
using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class GillaFriends : MonoBehaviour
{
    [Serializable]
    public class Person
    {
        public string id = "";

        public string name = "";
    }

    [Serializable]
    public class Friend
    {
        public string id = "";

        public string name = "";

        public string code = "";

        public bool on;

        public bool known;

        public int kind;

        public int players;

        public int most;
    }

    [Serializable]
    public class News
    {
        public long t;

        public string k = "";

        public string id = "";

        public string n = "";
    }

    // RECOVERY: unsure — the build's State has arrays (Friend[] / Person[] / News[]); Lists here because the
    // project's callers (GillaLeaderboard, GillaComputer.Party) count, index and search them as lists.
    // JsonUtility reads both the same.
    [Serializable]
    public class State
    {
        public List<Friend> friends = new List<Friend>();

        public List<Person> asking = new List<Person>();

        public List<Person> asked = new List<Person>();

        public List<Person> blocked = new List<Person>();

        public List<News> inbox = new List<News>();

        public int page;

        public int pages;

        public long now;

        public string refused = "";
    }

    [Serializable]
    private class Reply
    {
        public string did;

        public string name;

        public string refused;
    }

    private const string BlockedKey = "Gilla.Friends.Blocked";

    private const string OfflineKey = "Gilla.Friends.Offline";

    private const string SeenKey = "Gilla.Friends.Seen";

    private static GillaFriends instance;

    private static HashSet<string> blocked;

    private static State now;

    public static State Preview;

    private bool busy;

    private bool wasWatched;

    private float nextLook;

    private float nextPresence;

    private float watchedAt;

    private float lastLookAt;

    private readonly Queue<(string function, string id, string name, bool? yes)> waiting;

    private string nameSaid;

    private int page;

    private string presenceSaid;

    private Friend joining;

    private long partyAskSeen;

    private NetworkBootstrap.Lobby fromKind;

    private string fromCode;

    private float joinAsked;

    private float nameAgainAt;

    private float presenceAgainAt;

    private int presenceFails;

    public static State Now { get { return Preview ?? now; } }

    public static bool Heard { get; private set; }

    public static string Problem { get; private set; }

    public static string Said { get; private set; }

    public static float SaidAt { get; private set; }

    public static bool Busy { get { return instance != null && instance.busy; } }

    // On the way to a friend's lobby (Join).
    public static bool Joining { get { return instance != null && instance.joining != null; } }

    public static int Looks { get; private set; }

    public static string LastNotice { get; private set; }

    // Hidden from your friends (they see you offline).
    public static bool Offline
    {
        get { return PlayerPrefs.GetInt(OfflineKey, 0) == 1; }
        set
        {
            if (value == Offline) return;
            PlayerPrefs.SetInt(OfflineKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Say(value ? "YOU'RE OFFLINE TO YOUR FRIENDS" : "YOUR FRIENDS CAN SEE YOU");
            if (instance != null) instance.nextPresence = 0f;
        }
    }

    // News you haven't looked at yet.
    public static int Unseen
    {
        get
        {
            State s = Now;
            if (s.inbox == null) return 0;
            long seen = Seen;
            int n = 0;
            foreach (News news in s.inbox)
            {
                if (news != null && news.t > seen) n++;
            }
            return n;
        }
    }

    private static long Seen
    {
        get { return long.TryParse(PlayerPrefs.GetString(SeenKey, "0"), out long v) ? v : 0L; }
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
        SaidAt = -100f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaFriends");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaFriends>();
    }

    private static void LoadBlocked()
    {
        if (blocked != null) return;
        blocked = new HashSet<string>();
        foreach (string id in PlayerPrefs.GetString(BlockedKey, "").Split(','))
        {
            if (!string.IsNullOrEmpty(id)) blocked.Add(id);
        }
    }

    private static void SaveBlocked()
    {
        PlayerPrefs.SetString(BlockedKey, string.Join(",", blocked));
        PlayerPrefs.Save();
    }

    public static bool IsBlocked(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (Preview != null) return Preview.blocked != null && Preview.blocked.Exists(p => p != null && p.id == id);
        LoadBlocked();
        return blocked.Contains(id);
    }

    public static bool IsFriend(string id)
    {
        State s = Now;
        return s.friends != null && s.friends.Exists(f => f != null && f.id == id);
    }

    public static bool AsksYou(string id)
    {
        State s = Now;
        return s.asking != null && s.asking.Exists(p => p != null && p.id == id);
    }

    public static bool YouAsked(string id)
    {
        State s = Now;
        return s.asked != null && s.asked.Exists(p => p != null && p.id == id);
    }

    public static void MarkSeen()
    {
        State s = Now;
        long seen = Seen;
        long most = seen;
        if (s.inbox != null)
        {
            foreach (News news in s.inbox)
            {
                if (news != null) most = Math.Max(most, news.t);
            }
        }
        if (most == seen) return;
        PlayerPrefs.SetString(SeenKey, most.ToString());
        PlayerPrefs.Save();
    }

    public static string Line(News news)
    {
        if (news == null) return "";
        string n = string.IsNullOrEmpty(news.n) ? "SOMEONE" : news.n;
        switch (news.k)
        {
            case "youunblocked": return "YOU UNBLOCKED " + n;
            case "unadded": return n + " UNADDED YOU";
            case "blockedyou": return n + " BLOCKED YOU";
            case "asked": return n + " WANTS TO BE FRIENDS";
            case "youunadded": return "YOU UNADDED " + n;
            case "friends": return "YOU AND " + n + " ARE FRIENDS";
            case "youblocked": return "YOU BLOCKED " + n;
            case "partyasked": return n + " ASKED YOU INTO THEIR PARTY";
        }
        return n;
    }

    // Where a friend is, for the boards.
    public static string Where(Friend f)
    {
        if (f == null) return "...";
        if (f.on)
        {
            return string.IsNullOrEmpty(f.code) ? "NOT IN A LOBBY" : NetworkBootstrap.LabelOf(KindOf(f.kind));
        }
        return f.known ? "OFFLINE" : "...";
    }

    private static NetworkBootstrap.Lobby KindOf(int kind)
    {
        return (NetworkBootstrap.Lobby)Mathf.Clamp(kind, 0, 4);
    }

    private static void Say(string what)
    {
        Said = what;
        SaidAt = Time.unscaledTime;
    }

    // A friends board is being looked at: read the lists often.
    public static void Watched()
    {
        if (instance != null) instance.watchedAt = Time.unscaledTime;
    }

    // Read the lists again now (someone changed them: NetworkApe.RPC_Moderated).
    public static void Refresh()
    {
        if (instance != null) instance.nextLook = 0f;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (!GillaCloud.BeatStyle)
        {
            // OWNER: no sign-in (kept off on purpose) — a join that's under way is still seen through
            // (the build only got here signed in); joining never waits on a sign-in.
            Joins(t);
            Problem = "NOT SIGNED IN";
            GillaDisplayName.NotSignedIn();
            return;
        }
        if (GillaName.Real != nameSaid && t >= nameAgainAt) SaveName();
        GillaDisplayName.Tick(t);
        bool watched = t - watchedAt < 2f;
        if (watched && !wasWatched && t - lastLookAt > 5f) nextLook = 0f;
        wasWatched = watched;
        if (!busy)
        {
            if (waiting.Count >= 1)
            {
                (string function, string id, string name, bool? yes) next = waiting.Dequeue();
                Send(next.function, next.id, next.name, next.yes);
            }
            else if (t >= nextLook)
            {
                Look(t - watchedAt >= 2f);
            }
        }
        Presence(t);
        Joins(t);
    }

    // quick: nobody's looking at a board (the server can skip where your friends are).
    private void Look(bool quick)
    {
        busy = true;
        lastLookAt = Time.unscaledTime;
        Looks++;
        // RECOVERY: unsure — the build's spread share is a static constant; the default here.
        nextLook = Time.unscaledTime + GillaBackoff.Spread(quick ? 120f : 20f);
        Dictionary<string, object> args = new Dictionary<string, object>();
        args.Add("page", page);
        if (quick) args["quick"] = true;
        GillaCloud.FlushBoundsRipple("FriendsState", args, json =>
        {
            busy = false;
            State s;
            try
            {
                s = JsonUtility.FromJson<State>(json);
            }
            catch (ArgumentException)
            {
                Problem = "NO ANSWER";
                return;
            }
            if (s == null || !string.IsNullOrEmpty(s.refused))
            {
                Problem = s == null ? "NO ANSWER" : s.refused;
                return;
            }
            Take(s, false);
            if (!quick && s.pages >= 2) page = (s.page + 1) % s.pages;
        }, why =>
        {
            busy = false;
            Problem = why != null && why.StartsWith("no ") ? "NOT AVAILABLE YET" : "CAN'T REACH THE SERVER";
            Debug.LogWarning("[GillaFriends] couldn't read your friends: " + why);
        });
    }

    // RECOVERY: unsure — quick isn't read here in the build (its callers pass false).
    private void Take(State s, bool quick)
    {
        if (s == null) return;
        if (s.friends == null) s.friends = new List<Friend>();
        if (s.asking == null) s.asking = new List<Person>();
        if (s.asked == null) s.asked = new List<Person>();
        if (s.blocked == null) s.blocked = new List<Person>();
        if (s.inbox == null) s.inbox = new List<News>();
        if (Heard && Preview == null)
        {
            foreach (Person p in s.asking)
            {
                if (p == null || now.asking.Exists(q => q != null && q.id == p.id)) continue;
                Notice((string.IsNullOrEmpty(p.name) ? "SOMEONE" : p.name) + " WANTS TO BE FRIENDS", "ACCEPT ON THE FRIENDS BOARD");
            }
            foreach (Friend f in s.friends)
            {
                if (f == null || now.friends.Exists(q => q != null && q.id == f.id)) continue;
                if (!now.asked.Exists(q => q != null && q.id == f.id)) continue;
                Notice("YOU AND " + (string.IsNullOrEmpty(f.name) ? "THEM" : f.name) + " ARE FRIENDS", "THEY SAID YES");
            }
        }
        foreach (News n in s.inbox)
        {
            if (n == null || n.k != "partyasked" || n.t <= partyAskSeen) continue;
            partyAskSeen = n.t;
            GillaParty.Refresh();
        }
        foreach (Friend f in s.friends)
        {
            if (f == null) continue;
            f.code = NetworkBootstrap.Spoken(f.code, KindOf(f.kind));
        }
        // Friends the server didn't say where they are this time keep where they were.
        Dictionary<string, Friend> old = new Dictionary<string, Friend>();
        foreach (Friend f in now.friends)
        {
            if (f != null && f.known && f.id != null) old[f.id] = f;
        }
        for (int i = 0; i < s.friends.Count; i++)
        {
            Friend f = s.friends[i];
            if (f == null || f.known || f.id == null) continue;
            if (old.TryGetValue(f.id, out Friend o) && o != null) s.friends[i] = o;
        }
        now = s;
        Heard = true;
        Problem = "";
        LoadBlocked();
        blocked.Clear();
        foreach (Person p in s.blocked)
        {
            if (p != null && !string.IsNullOrEmpty(p.id)) blocked.Add(p.id);
        }
        SaveBlocked();
    }

    // Your name, for the server to show your friends.
    private void SaveName()
    {
        string name = GillaName.Real;
        nameSaid = name;
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string>();
        request.Data.Add("Name", name);
        request.Permission = UserDataPermission.Private;
        PlayFabClientAPI.UpdateUserData(request, _ => { }, error =>
        {
            nameSaid = null;
            nameAgainAt = Time.unscaledTime + 15f;
            Debug.LogWarning("[GillaFriends] couldn't save your name: " + error.GenerateErrorReport());
        });
    }

    // Where you are, for the server to show your friends: again when it changes, and every ~90 s.
    private void Presence(float t)
    {
        if (presenceAgainAt > t) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        bool inRoom = boot != null && boot.Runner != null && boot.Runner.IsRunning && boot.Runner.SessionInfo != null && boot.Runner.SessionInfo.IsValid;
        string code = "";
        int kind = boot != null ? (int)boot.Kind : 0;
        int taken = 0;
        int most = 0;
        bool notFull = true;
        if (inRoom)
        {
            code = NetworkBootstrap.Said(boot.RoomCode, boot.Kind);
            // RECOVERY: unsure — the build's NetworkBootstrap.CellSpan; the room's player count here.
            taken = boot.PlayerCount;
            most = NetworkBootstrap.PlacesIn(boot.Runner.SessionInfo);
            notFull = !GillaParty.Leading || most < 1 || taken < most;
        }
        int offline = Offline ? 1 : 0;
        string key = kind + "|" + code + "|" + offline + (notFull ? "" : "|full");
        if (nextPresence > t && key == presenceSaid) return;
        presenceSaid = key;
        nextPresence = t + GillaBackoff.Spread(90f);
        string value = kind + "|" + code + "|" + taken + "|" + most + "|" + offline + "|" + DateTime.UtcNow.Ticks;
        UpdateUserDataRequest request = new UpdateUserDataRequest();
        request.Data = new Dictionary<string, string>();
        request.Data.Add("Presence", value);
        request.Permission = UserDataPermission.Private;
        PlayFabClientAPI.UpdateUserData(request, _ => presenceFails = 0, error =>
        {
            presenceSaid = null;
            presenceFails++;
            presenceAgainAt = Time.unscaledTime + GillaBackoff.Retry(presenceFails, 5f, 120f);
            Debug.LogWarning("[GillaFriends] couldn't say where you are: " + error.GenerateErrorReport());
        });
    }

    public static void Ask(string id, string name)
    {
        Do("FriendAsk", id, name, null);
    }

    public static void Answer(string id, string name, bool yes)
    {
        Do("FriendAnswer", id, name, yes);
    }

    public static void Cancel(string id, string name)
    {
        Do("FriendCancel", id, name, null);
    }

    public static void Remove(string id, string name)
    {
        Do("FriendRemove", id, name, null);
    }

    public static void Block(string id, string name)
    {
        LoadBlocked();
        if (!string.IsNullOrEmpty(id) && blocked.Add(id)) SaveBlocked();
        Do("FriendBlock", id, name, null);
    }

    public static void Unblock(string id, string name)
    {
        Do("FriendUnblock", id, name, null);
    }

    private static void Do(string function, string id, string name, bool? yes)
    {
        if (instance == null || string.IsNullOrEmpty(id)) return;
        // OWNER: no sign-in (kept off on purpose) — friends changes are cloud calls; joining rooms isn't.
        if (!GillaCloud.BeatStyle)
        {
            Say("NOT SIGNED IN");
            return;
        }
        if (instance.busy || instance.waiting.Count >= 1)
        {
            foreach ((string function, string id, string name, bool? yes) w in instance.waiting)
            {
                if (w.function == function && w.id == id) return;
            }
            instance.waiting.Enqueue((function, id, name, yes));
            Say("ONE MOMENT...");
            return;
        }
        instance.Send(function, id, name, yes);
    }

    private void Send(string function, string id, string name, bool? yes)
    {
        busy = true;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args.Add("id", id);
        if (yes.HasValue) args["yes"] = yes.Value;
        if (!string.IsNullOrEmpty(name) && name != "...") args["name"] = name;
        GillaCloud.FlushBoundsRipple(function, args, json =>
        {
            busy = false;
            Reply a;
            try
            {
                a = JsonUtility.FromJson<Reply>(json);
            }
            catch (ArgumentException)
            {
                a = null;
            }
            Say(Outcome(function, a, name));
            if (a != null)
            {
                if (a.did == "unblocked")
                {
                    LoadBlocked();
                    if (blocked.Remove(id)) SaveBlocked();
                }
                if (!string.IsNullOrEmpty(a.did)) Nudge(id);
            }
            if (a == null || !string.IsNullOrEmpty(a.refused))
            {
                Debug.LogWarning("[GillaFriends] " + function + " for " + id + " refused: " + (a == null ? "no answer" : a.refused));
            }
            nextLook = 0f;
        }, why =>
        {
            busy = false;
            Say(why != null && why.StartsWith("no ") ? "NOT AVAILABLE YET" : "CAN'T REACH THE SERVER");
            Debug.LogWarning("[GillaFriends] " + function + " didn't go through: " + why);
            nextLook = 0f;
        });
    }

    // Tell the player here it's about to read its lists now (RPC_Moderated).
    private static void Nudge(string id)
    {
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.IsLocal || a.Object == null || !a.Object.IsValid) continue;
            if (a.AccountId != id) continue;
            a.RPC_Moderated();
            break;
        }
    }

    private static void Notice(string title, string line)
    {
        LastNotice = title;
        GillaToast.Show(0, title, line, false);
    }

    public static void TakeForTest(State s)
    {
        if (instance != null) instance.Take(s, false);
    }

    private static string Outcome(string function, Reply a, string name)
    {
        string who = string.IsNullOrEmpty(name) || name == "..." ? "THEM" : name;
        if (a == null) return "NO ANSWER: TRY AGAIN";
        switch (a.did)
        {
            case "removed": return "UNADDED " + who;
            case "unblocked": return "UNBLOCKED " + who;
            case "asked": return "ASKED " + who;
            case "declined": return "SAID NO TO " + who;
            case "cancelled": return "CANCELLED " + who;
            case "friends": return "YOU AND " + who + " ARE FRIENDS";
            case "blocked": return "BLOCKED " + who;
        }
        switch (a.refused)
        {
            case "you-blocked": return "UNBLOCK THEM FIRST";
            case "not-asked":
                // RECOVERY: unsure — the non-cancel answer here is read from the string's place in the build.
                return function == "FriendCancel" ? "YOU HADN'T ASKED THEM" : who + " TOOK BACK ASKING YOU";
            case "not-signed-in": return "NOT SIGNED IN YET";
            case "full": return "SOMEONE'S LIST IS FULL";
            case "bad-player":
            case "no-such-player": return who + " ISN'T SIGNED IN YET: TRY AGAIN SOON";
            case "already":
                // RECOVERY: unsure — as for not-asked.
                return function == "FriendBlock" ? "YOU'VE BLOCKED " + who + " ALREADY" : "YOU'RE FRIENDS ALREADY";
            case "cant": return "YOU CAN'T ADD THEM";
            case "not-friends": return "YOU WEREN'T FRIENDS";
            case "asked-already": return "YOU'VE ASKED THEM ALREADY";
            case "not-blocked": return "THEY WEREN'T BLOCKED";
        }
        return "COULDN'T DO THAT (" + (a.refused ?? "").ToUpperInvariant() + ")";
    }

    // To a friend's lobby.
    // OWNER: no sign-in (kept off on purpose) — nothing here asks for one: anyone can join anyone's lobby.
    public static void Join(Friend f)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (instance == null || boot == null || f == null) return;
        if (!f.on)
        {
            Say(f.name + " IS OFFLINE");
            return;
        }
        if (string.IsNullOrEmpty(f.code))
        {
            Say(f.name + " ISN'T IN A LOBBY");
            return;
        }
        int places = NetworkBootstrap.Places(f.most);
        if (places >= 1 && f.players >= places)
        {
            Say("THAT LOBBY IS FULL");
            return;
        }
        NetworkBootstrap.Lobby kind = KindOf(f.kind);
        bool inRoom = boot.Runner != null && boot.Runner.IsRunning;
        if (inRoom && boot.Kind == kind && boot.RoomCode == f.code)
        {
            Say("YOU'RE WITH " + f.name + " ALREADY");
            return;
        }
        if (instance.joining != null)
        {
            Say("STILL JOINING A LOBBY");
            return;
        }
        instance.joining = f;
        instance.fromKind = boot.Kind;
        instance.fromCode = inRoom ? boot.RoomCode : "";
        instance.joinAsked = Time.unscaledTime;
        Say("JOINING " + f.name + "...");
        boot.JoinLobby(kind, f.code);
    }

    // A join under way: there (JOINED, and to the lobby's arrival spot), or not (back where you were).
    private void Joins(float t)
    {
        Friend j = joining;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (j == null || boot == null) return;
        float since = t - joinAsked;
        if (since < 0.5f) return;
        if (since < 30f && boot.Joining) return;
        joining = null;
        NetworkBootstrap.Lobby kind = KindOf(j.kind);
        if (boot.Runner != null && boot.Runner.IsRunning && boot.RoomCode == j.code && boot.Kind == kind)
        {
            if ((j.kind > 0 || kind != fromKind) && GillaModeButton.Arrival(kind, out Transform at))
            {
                GillaTeleport.To(at.position, at.forward);
            }
            Say("JOINED " + j.name);
            nextPresence = 0f;
            return;
        }
        // RECOVERY: unsure — the build also says "<name> HAS MOVED: TRY AGAIN SOON" when the room it tried
        // (NetworkBootstrap.SnapTimer of the code) is the one that was gone; the project's NetworkBootstrap
        // doesn't keep that, so it says COULDN'T JOIN then.
        Say(boot.RoomLabel == "ROOM FULL" ? "THAT LOBBY IS FULL" : "COULDN'T JOIN " + j.name);
        boot.JoinLobby(fromKind, fromCode);
    }

    public GillaFriends()
    {
        watchedAt = -100f;
        lastLookAt = -100f;
        waiting = new Queue<(string function, string id, string name, bool? yes)>();
    }

    static GillaFriends()
    {
        now = new State();
        Problem = "";
        Said = "";
        LastNotice = "";
        SaidAt = -100f;
    }
}
