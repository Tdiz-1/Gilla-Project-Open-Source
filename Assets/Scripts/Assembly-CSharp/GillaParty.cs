// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build. The build's party lives on the game's server (CloudScript through
// GillaCloud.FlushBoundsRipple):
//  - "PartyState" is read now and then (every 5 s while the computer's PARTY page is watched, slower
//    otherwise) and gives the leader, the members, who's invited, who asks you in, and where the leader
//    is (at: lobby kind, code, players, places). Changes are told in toasts.
//  - "PartyInvite" / "PartyAnswer" / "PartyLeave" / "PartyKick" change it; one at a time, the rest wait.
//  - A member follows the leader: when the leader's in a lobby you're not in, you join it
//    (GillaFriends.Join), unless it's full.
//  - The leader checks the lobby has places for the members still to come; a public one that hasn't for
//    10 s: off to a new public lobby of your own (NetworkBootstrap.JoinOwnPublic); a code: just told.
//  - A party left from a session over 10 minutes ago is left (PlayerPrefs "Gilla.Party.Alive").
// OWNER: no sign-in (kept off on purpose) — the party itself is on the cloud, so it's read only when
// signed in, but following the leader into a room goes through GillaFriends.Join / NetworkBootstrap,
// which never ask for a sign-in: rooms stay joinable by anyone.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using PlayFab;
using UnityEngine;

public class GillaParty : MonoBehaviour
{
    [Serializable]
    public class Member
    {
        public string id = "";

        public string name = "";

        public bool lead;
    }

    [Serializable]
    public class Ask
    {
        public string id = "";

        public string name = "";
    }

    [Serializable]
    public class Where
    {
        public bool on;

        public int kind;

        public int players;

        public int most;

        public string code = "";
    }

    // RECOVERY: unsure — the build's State has arrays (Member[] / Ask[]); Lists here because the project's
    // callers (GillaComputer.Party) count and keep them as lists. JsonUtility reads both the same.
    [Serializable]
    public class State
    {
        public string leader = "";

        public string refused;

        public List<Member> members = new List<Member>();

        public List<Ask> invited = new List<Ask>();

        public List<Ask> asks = new List<Ask>();

        public Where at = new Where();

        public bool ended;

        public long now;
    }

    [Serializable]
    private class Reply
    {
        public string did;

        public string name;

        public string refused;
    }

    public enum RoomForParty
    {
        Fits = 0,
        Move = 1,
        Tell = 2
    }

    private const string AliveKey = "Gilla.Party.Alive";

    private static GillaParty instance;

    private static State now;

    public static State Preview;

    public static int Version { get; private set; }

    public static bool Heard { get; private set; }

    public static string Said { get; private set; }

    public static float SaidAt { get; private set; }

    public static int Looks { get; private set; }

    public static string TestYou;

    public static Action<string, Dictionary<string, object>> TestSend;

    public static GillaFriends.Friend FollowedTo { get; private set; }

    public static Action<GillaFriends.Friend> TestJoin;

    public static Action TestMove;

    public static int Moves { get; private set; }

    private bool busy;

    private bool started;

    private bool wasWatched;

    private float nextLook;

    private float watchedAt;

    private float aliveAt;

    private float followedAt;

    private string followed;

    private readonly Queue<(string function, string id, string name, bool? yes)> waiting;

    private readonly HashSet<string> askSeen;

    private float noRoomSince;

    private float movedAt;

    private string leadRoom;

    private bool told;

    private readonly List<string> movedFor;

    private readonly Dictionary<string, float> notComing;

    public static State Now { get { return Preview ?? now; } }

    // RECOVERY: unsure — the build reads PlayFab's own id for you (PlayFabSettings.staticPlayer.PlayFabId);
    // the project's NetworkBootstrap.PlayerId / GillaCloud.CornerArm are the same id once signed in.
    public static string You
    {
        get
        {
            if (TestYou != null) return TestYou;
            string id = PlayFabSettings.staticPlayer != null ? PlayFabSettings.staticPlayer.PlayFabId : null;
            return (id ?? "").ToUpperInvariant();
        }
    }

    public static bool InParty { get { return !string.IsNullOrEmpty(Now.leader); } }

    public static bool Leading { get { return InParty && string.Equals(Now.leader, You, StringComparison.OrdinalIgnoreCase); } }

    public static string LeaderName
    {
        get
        {
            State s = Now;
            if (s.members != null)
            {
                foreach (Member m in s.members)
                {
                    if (m != null && m.lead) return m.name ?? "";
                }
            }
            return "";
        }
    }

    public static bool IsMember(string id)
    {
        State s = Now;
        return s.members != null && s.members.Exists(m => m != null && string.Equals(m.id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsInvited(string id)
    {
        State s = Now;
        return s.invited != null && s.invited.Exists(a => a != null && string.Equals(a.id, id, StringComparison.OrdinalIgnoreCase));
    }

    // In the party, not its leader, and in the leader's room.
    public static bool WithLeader { get { return InParty && !Leading && ApeHere(Now.leader); } }

    public static bool Busy { get { return instance != null && (instance.busy || instance.waiting.Count > 0); } }

    // The leader, with members online somewhere else.
    public static bool WantsOwnRoom { get { return Leading && OthersOnline(Time.unscaledTime, null) > 0; } }

    // The leader, with every member online here.
    public static bool AllHere { get { return Leading && StillComing == 0; } }

    // The leader's members online but not here yet.
    public static int StillComing { get { return Leading ? OthersOnline(Time.unscaledTime, ApeHere) : 0; } }

    // The leader and the members online: who goes where the leader goes.
    public static int Going { get { return Leading ? OthersOnline(Time.unscaledTime, null) + 1 : 0; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        now = new State();
        Preview = null;
        Heard = false;
        Said = "";
        SaidAt = -100f;
        Version = 0;
        Looks = 0;
        TestYou = null;
        TestSend = null;
        FollowedTo = null;
        TestJoin = null;
        TestMove = null;
        Moves = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Make()
    {
        GameObject go = new GameObject("GillaParty");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaParty>();
    }

    // The computer's PARTY page is being looked at: read the party often.
    public static void Watched()
    {
        if (instance == null) return;
        instance.watchedAt = Time.unscaledTime;
        GillaFriends.Watched();
    }

    // Read the party again now (someone changed it: NetworkApe.RPC_Moderated).
    public static void Refresh()
    {
        if (instance != null) instance.nextLook = 0f;
    }

    private void Update()
    {
        // OWNER: no sign-in (kept off on purpose) — this only stops the cloud party being read when
        // you're not signed in; rooms and joining never wait on it.
        if (!GillaCloud.BeatStyle && TestSend == null) return;
        float t = Time.unscaledTime;
        bool watched = t - watchedAt < 2f;
        if (watched && !wasWatched) nextLook = 0f;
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
                Look();
            }
        }
        Alive(t);
        Follow(t, false);
        Lead(t);
    }

    private float NextEvery()
    {
        float since = Time.unscaledTime - watchedAt;
        if (!InParty) return since >= 2f ? float.PositiveInfinity : 5f;
        if (Leading) return since >= 2f ? 15f : 5f;
        if (WithLeader) return since >= 2f ? 30f : 5f;
        return 4f;
    }

    private void Look()
    {
        busy = true;
        Looks++;
        nextLook = Time.unscaledTime + 3f;
        GillaCloud.FlushBoundsRipple("PartyState", new Dictionary<string, object>(), json =>
        {
            busy = false;
            State s = null;
            try
            {
                s = JsonUtility.FromJson<State>(json);
            }
            catch (ArgumentException)
            {
                s = null;
            }
            if (s != null && string.IsNullOrEmpty(s.refused))
            {
                Take(s);
                // RECOVERY: unsure — the build's spread share is a static constant; the default here.
                nextLook = Time.unscaledTime + GillaBackoff.Spread(NextEvery());
                return;
            }
            nextLook = Time.unscaledTime + GillaBackoff.Spread(10f, 0.25f);
        }, why =>
        {
            busy = false;
            nextLook = Time.unscaledTime + GillaBackoff.Spread(15f, 0.25f);
            Debug.LogWarning("[GillaParty] couldn't read your party: " + why);
        });
    }

    private void Take(State s)
    {
        bool first = !started;
        started = true;
        if (s == null) return;
        if (s.members == null) s.members = new List<Member>();
        if (s.invited == null) s.invited = new List<Ask>();
        if (s.asks == null) s.asks = new List<Ask>();
        if (first && !string.IsNullOrEmpty(s.leader))
        {
            long ticks = long.TryParse(PlayerPrefs.GetString(AliveKey, "0"), out long v) ? v : 0L;
            double secs = (DateTime.UtcNow - new DateTime(Math.Max(0L, Math.Min(ticks, DateTime.MaxValue.Ticks)), DateTimeKind.Utc)).TotalSeconds;
            if (secs > 600.0)
            {
                Debug.Log(string.Format("[GillaParty] in a party from a session {0:0} minutes ago: left", secs / 60.0));
                Do("PartyLeave", "", "", null);
            }
        }
        if (Heard && Preview == null)
        {
            foreach (Ask a in s.asks)
            {
                if (a == null || askSeen.Contains(a.id ?? "")) continue;
                Notice((string.IsNullOrEmpty(a.name) ? "SOMEONE" : a.name) + " ASKED YOU INTO THEIR PARTY", "SAY YES ON THE COMPUTER'S PARTY PAGE", 0);
            }
            if (s.ended && InParty)
            {
                Notice(Leading ? "YOUR PARTY'S ENDED" : "YOU'RE OUT OF THE PARTY", Leading ? "" : "PARTY ENDED", 0);
            }
            else if (string.Equals(s.leader, You, StringComparison.OrdinalIgnoreCase))
            {
                foreach (Member m in s.members)
                {
                    if (m == null || m.lead) continue;
                    if (now.members.Exists(o => o != null && o.id == m.id)) continue;
                    Notice(Who(m.name) + " JOINED YOUR PARTY", "THEY'LL GO WHERE YOU GO", 0);
                }
                if (now.leader == s.leader)
                {
                    foreach (Member w in now.members)
                    {
                        if (w == null || w.lead) continue;
                        if (s.members.Exists(o => o != null && o.id == w.id)) continue;
                        Notice(Who(w.name) + " LEFT YOUR PARTY", "", 0);
                    }
                }
            }
        }
        foreach (Ask a in s.asks)
        {
            if (a != null) askSeen.Add(a.id ?? "");
        }
        bool changed = Sig(s) != Sig(now);
        if (now != null && s.leader != now.leader) followed = "";
        now = s;
        Heard = true;
        if (changed) Version++;
    }

    private static string Sig(State s)
    {
        if (s == null) return "";
        System.Text.StringBuilder b = new System.Text.StringBuilder(s.leader);
        if (s.members != null)
        {
            foreach (Member m in s.members)
            {
                if (m == null) continue;
                b.Append('|').Append(m.id).Append(m.name).Append(m.lead ? "*" : "");
            }
        }
        b.Append('/');
        if (s.invited != null)
        {
            foreach (Ask a in s.invited)
            {
                if (a == null) continue;
                b.Append('|').Append(a.id).Append(a.name);
            }
        }
        b.Append('/');
        if (s.asks != null)
        {
            foreach (Ask a in s.asks)
            {
                if (a == null) continue;
                b.Append('|').Append(a.id).Append(a.name);
            }
        }
        if (s.at != null)
        {
            b.Append('/').Append(s.at.on).Append(s.at.kind).Append(s.at.code).Append(s.at.players).Append(s.at.most);
        }
        return b.ToString();
    }

    private static string Who(string name)
    {
        return string.IsNullOrEmpty(name) ? "SOMEONE" : name;
    }

    // In a party: say so on the headset each minute (a party from a long-gone session is left).
    private void Alive(float t)
    {
        if (!InParty || t - aliveAt < 60f) return;
        aliveAt = t;
        PlayerPrefs.SetString(AliveKey, DateTime.UtcNow.Ticks.ToString());
        PlayerPrefs.Save();
    }

    private static bool ApeHere(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && a.Object != null && a.Object.IsValid && string.Equals(a.AccountId, id, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void Follow(float t)
    {
        Follow(t, false);
    }

    // A member: to the leader's lobby, if you aren't in it.
    private void Follow(float t, bool anyway)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (!InParty || Leading || boot == null) return;
        if (GillaIdle.Away) return;
        if (!anyway && (Busy0(boot) || GillaFriends.Joining)) return;
        Where at = Now.at;
        if (at == null || !at.on || string.IsNullOrEmpty(at.code)) return;
        int kindInt = Mathf.Clamp(at.kind, 0, 4);
        NetworkBootstrap.Lobby kind = (NetworkBootstrap.Lobby)kindInt;
        NetworkRunner runner = boot.Runner;
        if (runner != null && runner.IsRunning && boot.Kind == kind && boot.RoomCode == at.code) return;
        if (WithLeader) return;
        string key = kindInt + "|" + at.code + "|" + at.players + "|" + at.most;
        if (key == followed && t - followedAt < 20f) return;
        bool same = key == followed;
        followed = key;
        followedAt = t;
        string leader = Who(LeaderName);
        int places = NetworkBootstrap.Places(at.most);
        if (places >= 1 && at.players >= places)
        {
            if (!same) Notice("YOUR PARTY LEADER'S LOBBY IS FULL", "YOU'LL GO WHEN THERE'S ROOM", 2);
            return;
        }
        if (!same) Notice("FOLLOWING YOUR PARTY", "TO " + leader + "'S LOBBY", 2);
        GillaFriends.Friend f = new GillaFriends.Friend
        {
            id = Now.leader,
            name = leader,
            code = at.code,
            kind = kindInt,
            on = true,
            known = true,
            players = at.players,
            most = at.most
        };
        FollowedTo = f;
        // OWNER: no sign-in (kept off on purpose) — the join itself (GillaFriends.Join) asks for none.
        if (TestJoin != null) TestJoin(f);
        else GillaFriends.Join(f);
    }

    // The build's NetworkBootstrap.TrailCone: joining, or in no room.
    // RECOVERY: unsure — the build's TrailCone also looks at the start-up tiles (frameTiles / PadPalm),
    // which the project's NetworkBootstrap doesn't have under those names.
    private static bool Busy0(NetworkBootstrap boot)
    {
        return boot.Joining || boot.Runner == null || !boot.Runner.IsRunning;
    }

    public static void FollowForTest(float t)
    {
        if (instance != null) instance.Follow(t, true);
    }

    public static void ResetFollowForTest()
    {
        if (instance != null)
        {
            instance.followed = "";
            instance.followedAt = -100f;
        }
        FollowedTo = null;
    }

    public static RoomForParty RoomFor(int missing, int free, bool open, bool isPublic)
    {
        if (missing <= 0 || (free >= missing && open)) return RoomForParty.Fits;
        return isPublic ? RoomForParty.Move : RoomForParty.Tell;
    }

    // The members (not you, not the leader) online and not skipped; into gets their ids.
    private static int OthersOnline(float t, Func<string, bool> skip, List<string> into = null)
    {
        int n = 0;
        State s = Now;
        if (s.members == null) return 0;
        string you = You;
        foreach (Member m in s.members)
        {
            if (m == null || m.lead || string.IsNullOrEmpty(m.id)) continue;
            if (string.Equals(m.id, you, StringComparison.OrdinalIgnoreCase)) continue;
            if (skip != null && skip(m.id)) continue;
            if (instance != null && instance.notComing.TryGetValue(m.id, out float until) && until > t) continue;
            GillaFriends.State fs = GillaFriends.Now;
            GillaFriends.Friend f = fs != null && fs.friends != null
                ? fs.friends.Find(x => x != null && string.Equals(x.id, m.id, StringComparison.OrdinalIgnoreCase))
                : null;
            if (f != null && f.known && !f.on) continue;
            n++;
            if (into != null) into.Add(m.id);
        }
        return n;
    }

    // The leader: whether this lobby has places for the members still to come.
    private void Lead(float t)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        SessionInfo info = runner != null && runner.IsRunning ? runner.SessionInfo : null;
        if (!Leading || boot == null) return;
        if (Busy0(boot))
        {
            noRoomSince = -1f;
            return;
        }
        if (GillaFriends.Joining || info == null || !info.IsValid) return;
        int apes = 0;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && a.Object != null && a.Object.IsValid) apes++;
        }
        int taken = runner.ActivePlayers.Count();
        LeadHere(t, info.Name, boot.IsPublicRoom, NetworkBootstrap.Places(info.MaxPlayers), Math.Max(taken, info.PlayerCount), apes, info.IsOpen);
    }

    // RECOVERY: unsure — this is the build's private LeadIn (renamed: the project's NetworkBootstrap.Party
    // calls a static LeadIn with the same arguments that gives the fit back; that one's kept below).
    private void LeadHere(float t, string room, bool isPublic, int places, int taken, int apes, bool open)
    {
        if (room != leadRoom)
        {
            leadRoom = room;
            told = false;
            noRoomSince = -1f;
        }
        foreach (string id in new List<string>(notComing.Keys))
        {
            if (ApeHere(id) || notComing[id] <= t) notComing.Remove(id);
        }
        if (movedFor.Count >= 1 && t - movedAt > 60f)
        {
            foreach (string id in movedFor)
            {
                if (!ApeHere(id)) notComing[id] = t + 600f;
            }
            movedFor.Clear();
        }
        List<string> coming = new List<string>();
        int others = OthersOnline(t, ApeHere, coming);
        int short0 = others - Math.Max(0, taken - apes);
        int missing = Math.Max(0, short0);
        int free = places - taken;
        if (short0 < 1 || (free >= missing && open))
        {
            noRoomSince = -1f;
            return;
        }
        if (noRoomSince < 0f) noRoomSince = t;
        if (t - noRoomSince < 10f) return;
        if (!isPublic)
        {
            if (!told)
            {
                told = true;
                Notice("YOUR PARTY CAN'T ALL GET IN", "THIS CODE'S LOBBY IS FULL", 2);
            }
            return;
        }
        if (t - movedAt < 90f) return;
        movedAt = t;
        noRoomSince = -1f;
        movedFor.Clear();
        movedFor.AddRange(coming);
        Moves++;
        Debug.Log(string.Format("[GillaParty] no room in '{0}' for {1} of your party ({2} of {3} places free{4}): off to a new public lobby of your own",
            room, missing, Math.Max(0, free), places, open ? "" : ", closed"));
        Notice("NO ROOM HERE FOR YOUR PARTY", "OFF TO A LOBBY WITH ROOM FOR EVERYONE", 2);
        // RECOVERY: unsure — the build calls NetworkBootstrap.FillStage; the project's JoinOwnPublic is the
        // nearest (a new public lobby of your own).
        if (TestMove != null) TestMove();
        else if (NetworkBootstrap.Instance != null) NetworkBootstrap.Instance.JoinOwnPublic();
    }

    // RECOVERY: kept for project callers (not in build) — NetworkBootstrap.Party asks whether a room fits
    // the members coming (apes: how many); nothing moves here.
    public static RoomForParty LeadIn(float t, string room, bool isPublic, int places, int taken, int apes, bool open)
    {
        return RoomFor(apes, places - taken, open, isPublic);
    }

    public static void LeadForTest(float t, string room, bool isPublic, int places, int taken, int apes, bool open)
    {
        if (instance != null) instance.LeadHere(t, room, isPublic, places, taken, apes, open);
    }

    public static void ResetLeadForTest()
    {
        if (instance != null)
        {
            instance.leadRoom = "";
            instance.noRoomSince = -1f;
            instance.told = false;
            instance.movedFor.Clear();
            instance.notComing.Clear();
        }
        Moves = 0;
    }

    public static void Invite(string id, string name)
    {
        Do("PartyInvite", id, name, null);
    }

    public static void Answer(string leaderId, string name, bool yes)
    {
        Do("PartyAnswer", leaderId, name, yes);
    }

    public static void Leave()
    {
        Do("PartyLeave", "", "", null);
    }

    public static void Kick(string id, string name)
    {
        Do("PartyKick", id, name, null);
    }

    private static void Do(string function, string id, string name, bool? yes)
    {
        if (instance == null) return;
        // OWNER: no sign-in (kept off on purpose) — party changes are cloud calls; joining rooms isn't.
        if (!GillaCloud.BeatStyle && TestSend == null)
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
        if (!string.IsNullOrEmpty(id)) args["id"] = id;
        if (yes.HasValue) args["yes"] = yes.Value;
        if (TestSend != null)
        {
            TestSend(function, args);
            busy = false;
            Say("SENT " + function);
            return;
        }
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
            if (a != null && a.did == "invited") Nudge(id);
            if (a == null || !string.IsNullOrEmpty(a.refused))
            {
                Debug.LogWarning("[GillaParty] " + function + " " + id + " refused: " + (a == null ? "no answer" : a.refused));
            }
            nextLook = 0f;
        }, why =>
        {
            busy = false;
            Say(why != null && why.StartsWith("no ") ? "NOT AVAILABLE YET" : "CAN'T REACH THE SERVER");
            Debug.LogWarning("[GillaParty] " + function + " didn't go through: " + why);
            nextLook = 0f;
        });
    }

    // Tell the player you asked to read their party now (RPC_Moderated: they read friends and party again).
    private static void Nudge(string id)
    {
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null || a.IsLocal || a.Object == null || !a.Object.IsValid) continue;
            if (!string.Equals(a.AccountId, id, StringComparison.OrdinalIgnoreCase)) continue;
            a.RPC_Moderated();
            break;
        }
    }

    private static void Say(string what)
    {
        Said = what;
        SaidAt = Time.unscaledTime;
        Version++;
    }

    private static void Notice(string title, string line, int hand = 0)
    {
        GillaToast.Show(hand, title, line, false);
    }

    private static string Outcome(string function, Reply a, string name)
    {
        string who = Who(name);
        if (a == null) return "NO ANSWER: TRY AGAIN";
        switch (a.did)
        {
            case "invited": return "ASKED " + who + " IN";
            case "joined": return "YOU'RE IN " + Who(a.name) + "'S PARTY";
            case "declined": return "SAID NO TO " + Who(a.name);
            case "left": return "YOU LEFT THE PARTY";
            case "ended": return "YOUR PARTY'S ENDED";
            case "kicked": return "LET " + Who(a.name) + " GO";
        }
        switch (a.refused)
        {
            case "in-party": return who + " IS IN YOUR PARTY ALREADY";
            case "not-in-party": return "YOU'RE NOT IN A PARTY";
            case "not-leader": return "ONLY THE LEADER ASKS PEOPLE IN";
            case "no-such-player":
            case "bad-player": return who + " ISN'T SIGNED IN YET";
            case "gone":
            case "not-asked": return "INVITE EXPIRED";
            case "you-blocked": return "UNBLOCK " + who + " FIRST";
            case "not-signed-in": return "NOT SIGNED IN YET";
            case "not-friends": return who + " ISN'T YOUR FRIEND";
            case "full": return "THE PARTY'S FULL (" + 5 + ")";
            case "cant": return "YOU CAN'T ASK " + who;
        }
        return "COULDN'T DO THAT (" + (a.refused ?? "").ToUpperInvariant() + ")";
    }

    public static void TakeForTest(State s)
    {
        if (instance != null) instance.Take(s);
    }

    // ---- kept for project callers (not in build) ----

    // RECOVERY: kept for project callers (not in build): said on the PARTY page and shown in a toast.
    public static void Tell(string what)
    {
        if (string.IsNullOrEmpty(what)) return;
        Say(what);
        Notice("PARTY", what, 0);
    }

    // RECOVERY: kept for project callers (not in build): the members here near the computer (or near you).
    public static List<NetworkApe> NearComputer()
    {
        List<NetworkApe> near = new List<NetworkApe>();
        if (!Leading) return near;
        Bounds corner = GillaComputer.Corner;
        corner.Expand(1f);
        NetworkApe me = NetworkApe.Local;
        Vector3 mine = me != null && me.head != null ? me.head.position : (Camera.main != null ? Camera.main.transform.position : corner.center);
        string you = You;
        foreach (Member m in Now.members)
        {
            if (m == null || string.Equals(m.id, you, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (NetworkApe a in NetworkApe.All)
            {
                if (a == null || a.IsLocal || !string.Equals(a.AccountId, m.id, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 at = a.head != null ? a.head.position : a.transform.position;
                Vector3 flat = at;
                flat.y = corner.center.y;
                if (corner.Contains(flat) || (at - mine).sqrMagnitude <= 9f) near.Add(a);
                break;
            }
        }
        return near;
    }

    // RECOVERY: kept for project callers (not in build): the build's members follow the leader through the
    // party's "at" (Follow), so the leader's moves are only logged here.
    public static void Go(List<NetworkApe> who, NetworkBootstrap.Lobby kind, string code, bool visible)
    {
        if (!Leading) return;
        Debug.Log("[GillaParty] the leader's off to " + NetworkBootstrap.LabelOf(kind) + " '" + code + "': the party follows");
    }

    // RECOVERY: kept for project callers (not in build): see Go.
    public static void StandBy(List<NetworkApe> who, NetworkBootstrap.Lobby kind, string code)
    {
        if (!Leading) return;
        Debug.Log("[GillaParty] the leader's looking at " + NetworkBootstrap.LabelOf(kind) + " '" + code + "' first");
    }

    // RECOVERY: kept for project callers (not in build): see Go; a refusal is said on the PARTY page.
    public static void Word(string said, string code, NetworkBootstrap.Lobby kind, bool isPublic)
    {
        if (!Leading) return;
        if (!string.IsNullOrEmpty(said)) Say(said);
    }

    // RECOVERY: kept for project callers (not in build): NetworkApe.RPC_Party's messages aren't used by the
    // build's party (it's on the server), so they're dropped.
    public static void Got(NetworkApe from, byte kind, string a, string b, int n)
    {
    }

    public GillaParty()
    {
        watchedAt = -100f;
        followedAt = -100f;
        followed = "";
        leadRoom = "";
        noRoomSince = -1f;
        waiting = new Queue<(string function, string id, string name, bool? yes)>();
        askSeen = new HashSet<string>();
        movedFor = new List<string>();
        notComing = new Dictionary<string, float>();
    }

    static GillaParty()
    {
        now = new State();
        Said = "";
        SaidAt = -100f;
    }
}
