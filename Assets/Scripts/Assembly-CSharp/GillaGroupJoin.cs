// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL and ARM64 of GillaGroupJoin), not the original source.
// Taking the apes standing at a computer along to a public lobby. Start: you're in a code (private) room and
// press a lobby on the computer: the group is everyone by its screen (Group); one alone just goes. A group
// finds the fullest public room of that lobby with places for all of them (Find / Fullest: a short Photon
// connection of its own into the lobby's room list), else a new public code; each one by the screen is told
// to go there (NetworkApe.RPC_GroupGo), you're put at the lobby's arrival point, and after a moment you go
// too (Go). A told ape goes only when it's in a code room, the code is one of the game's public rooms and it
// stands at a computer (MayGo). What the computer says meanwhile: Said / Saying / Version.
//  - On-screen text is the build's exactly.
//  - The build uses Photon Realtime 5 (RealtimeClient, EventBetter, ConnectionHandler); this project has
//    Realtime 4, so the room list comes through LoadBalancingClient and its lobby callbacks (as GillaOnline).
//  - OPEN SOURCE: no sign-in: the look at the rooms never carries custom auth.
using System;
using System.Collections;
using System.Collections.Generic;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;

public class GillaGroupJoin : MonoBehaviour
{
    private static GillaGroupJoin instance;

    // Tests: stands in for the look at the rooms (kind, n, leaving -> code).
    public static Func<NetworkBootstrap.Lobby, int, string, string> TestFullest;

    public static bool Busy { get; private set; }

    public static string Said { get; private set; } = "";

    public static float SaidAt { get; private set; } = -100f;

    public static int Version { get; private set; }

    // Something to show: what was said, while busy or for 5 s after.
    public static bool Saying
    {
        get
        {
            if (string.IsNullOrEmpty(Said)) return false;
            if (Busy) return true;
            return Time.unscaledTime - SaidAt < 5f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        instance = null;
        Busy = false;
        Said = "";
        SaidAt = -100f;
        Version = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Make()
    {
        GameObject go = new GameObject("GillaGroupJoin");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GillaGroupJoin>();
    }

    // In a code room: in a room that's settled (not joining) and not one the public can find.
    public static bool InCode
    {
        get
        {
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot == null || boot.Joining) return false;
            NetworkRunner r = boot.Runner;
            if (r == null || !r.IsRunning) return false;
            if (r.SessionInfo == null) return false;
            return !boot.IsPublicRoom;
        }
    }

    // The apes by the computer's screen: within 2.5 m up or down and 3.5 m across.
    public static List<NetworkApe> Group(GillaComputer at)
    {
        List<NetworkApe> group = new List<NetworkApe>();
        if (at == null || at.screen == null) return group;
        Vector3 c = at.screen.bounds.center;
        if (NetworkApe.All == null) return group;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a == null) continue;
            NetworkObject obj = a.Object;
            if (obj == null) continue;
            // RECOVERY: unsure — the build tests the object's runner and a Fusion check on (runner, object)
            // that isn't named in the dump; taken as "the runner has the object".
            if (!obj.Runner || !obj.Runner.Exists(obj)) continue;
            if (a.head == null) continue;
            Vector3 h = a.head.position;
            if (Mathf.Abs(h.y - c.y) >= 2.5f) continue;
            float dx = h.x - c.x;
            float dz = h.z - c.z;
            if (dx * dx + dz * dz >= 12.25f) continue;
            group.Add(a);
        }
        return group;
    }

    // How many would go from this computer (you included; 1 when not in a code room).
    public static int Going(GillaComputer at)
    {
        if (!InCode) return 1;
        List<NetworkApe> g = Group(at);
        return g.Count > 1 ? g.Count : 1;
    }

    private static bool Near(Vector3 head, Vector3 screen, float reach)
    {
        if (Mathf.Abs(head.y - screen.y) >= 2.5f) return false;
        float dx = head.x - screen.x;
        float dz = head.z - screen.z;
        return dx * dx + dz * dz < reach * reach;
    }

    // A lobby pressed on the computer.
    public static void Start(GillaComputer at, NetworkBootstrap.Lobby kind)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (instance == null || boot == null) return;
        if (Busy)
        {
            Say("ONE MOMENT...");
            return;
        }
        string place = PlaceOf(kind);
        if (!InCode)
        {
            Say("GOING TO " + place);
            Go(kind, "", null, true);
            return;
        }
        List<NetworkApe> group = Group(at);
        int n = group.Count > 1 ? group.Count : 1;
        Busy = true;
        if (n > 1)
        {
            Say("FINDING A " + place + " LOBBY FOR " + n.ToString() + "...");
        }
        else
        {
            Say("FINDING A " + place + " LOBBY...");
        }
        instance.StartCoroutine(instance.Send(kind, group, n));
    }

    // Finds the room, tells the group, puts you at the lobby's arrival point and goes after a moment.
    private IEnumerator Send(NetworkBootstrap.Lobby kind, List<NetworkApe> group, int n)
    {
        string code = null;
        yield return Find(kind, n, found => code = found);
        Busy = false;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) yield break;
        if (string.IsNullOrEmpty(code) || !boot.IsPublicCode(code))
        {
            code = NetworkBootstrap.NewPublicCode();
        }
        int told = 0;
        foreach (NetworkApe a in group)
        {
            if (a == null || a.IsLocal) continue;
            NetworkObject obj = a.Object;
            if (obj == null) continue;
            // RECOVERY: unsure — as in Group (the runner has the object).
            if (!obj.Runner || !obj.Runner.Exists(obj)) continue;
            a.RPC_GroupGo((byte)kind, code);
            told++;
        }
        Debug.Log(string.Format("[GillaGroupJoin] {0} off to {1}'s public room {2} ({3} told)", n, NetworkBootstrap.PlaceOf(kind), code, told));
        if (told > 0)
        {
            Say("GOING TO " + PlaceOf(kind) + " WITH " + told.ToString() + (told == 1 ? " OTHER" : " OTHERS"));
        }
        else
        {
            Say("GOING TO " + PlaceOf(kind));
        }
        Transform t;
        if (GillaModeButton.Arrival(kind, out t))
        {
            GillaTeleport.To(t.position, t.forward);
        }
        if (told >= 1)
        {
            yield return new WaitForSecondsRealtime(0.6f);
        }
        Go(kind, code, null, false);
    }

    // A group go heard (NetworkApe.RPC_GroupGo): only to one of the game's public rooms, from a code room,
    // while you and the one who sent it stand at the same computer.
    public static bool MayGo(Vector3 from, byte kind, string code)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        Camera cam = Camera.main;
        if (boot == null) return false;
        if (kind > 4 || cam == null) return false;
        if (!boot.IsPublicCode(code)) return false;
        if (!InCode) return false;
        GillaComputer[] all = UnityEngine.Object.FindObjectsByType<GillaComputer>(FindObjectsSortMode.None);
        if (all == null || all.Length < 1) return false;
        for (int i = 0; i < all.Length; i++)
        {
            GillaComputer c = all[i];
            if (c == null || c.screen == null) continue;
            Vector3 s = c.screen.bounds.center;
            if (!Near(from, s, 4.5f)) continue;
            Transform you = cam.transform;
            if (you == null) continue;
            if (Near(you.position, s, 4f)) return true;
        }
        return false;
    }

    // Goes to a kind of lobby (code: that public room; "": the lobby's own pick). by: who took you (a toast).
    public static void Go(NetworkBootstrap.Lobby kind, string code, string by, bool teleport = true)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        Transform t;
        if (teleport && GillaModeButton.Arrival(kind, out t))
        {
            GillaTeleport.To(t.position, t.forward);
        }
        if (by != null)
        {
            // RECOVERY: the build's GillaToast.Show takes a 5th argument (none here); the project's has 4.
            GillaToast.Show(0, "GOING TO " + PlaceOf(kind), (by.Length > 0 ? by : "SOMEONE") + " TOOK YOUR GROUP", false);
        }
        if (string.IsNullOrEmpty(code))
        {
            boot.JoinLobby(kind, "");
        }
        else
        {
            boot.JoinGroup(kind, code);
        }
    }

    private static string PlaceOf(NetworkBootstrap.Lobby kind)
    {
        if (kind == NetworkBootstrap.Lobby.Regular) return "REGULAR";
        return NetworkBootstrap.PlaceOf(kind);
    }

    private static void Say(string what)
    {
        Said = what;
        SaidAt = Time.unscaledTime;
        Version++;
    }

    // The fullest public room with places for n, else a new public code (more than 6, or no bootstrap: new).
    private IEnumerator Find(NetworkBootstrap.Lobby kind, int n, Action<string> done)
    {
        string found = null;
        string fresh = NetworkBootstrap.NewPublicCode();
        if (n > 6 || NetworkBootstrap.Instance == null)
        {
            done(fresh);
            yield break;
        }
        yield return Fullest(kind, n, "", code => found = code);
        done(found ?? fresh);
    }

    // A short Photon connection into the kind's lobby: its room list, and the code of the fullest open public
    // room with places for n more (not leaving). done(null) when there's none or no list.
    public static IEnumerator Fullest(NetworkBootstrap.Lobby kind, int n, string leaving, Action<string> done)
    {
        if (TestFullest != null)
        {
            if (done != null) done(TestFullest(kind, n, leaving));
            yield break;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null)
        {
            if (done != null) done(null);
            yield break;
        }
        float began = Time.realtimeSinceStartup;
        FusionAppSettings config = PhotonAppSettings.Global.AppSettings.GetCopy();
        Photon.Realtime.AppSettings settings = ToRealtimeSettings(config);
        Photon.Realtime.LoadBalancingClient c = new Photon.Realtime.LoadBalancingClient(settings.Protocol);
        c.AuthValues = null;
        Listing listing = new Listing();
        listing.rooms = new Dictionary<string, Photon.Realtime.RoomInfo>();
        listing.listedAt = -1f;
        float inLobbyAt = -1f;
        c.AddCallbackTarget(listing);
        bool asked = false;
        if (c.ConnectUsingSettings(settings))
        {
            float until = began + 10f;
            while (Time.realtimeSinceStartup < until)
            {
                if (c.State == Photon.Realtime.ClientState.Disconnected) break;
                c.Service();
                float now = Time.realtimeSinceStartup;
                if (!asked && c.State == Photon.Realtime.ClientState.ConnectedToMasterServer)
                {
                    asked = c.OpJoinLobby(new Photon.Realtime.TypedLobby(boot.PublicLobbyOf(kind), Photon.Realtime.LobbyType.Default));
                }
                if (inLobbyAt < 0f && c.State == Photon.Realtime.ClientState.JoinedLobby)
                {
                    inLobbyAt = now;
                }
                // half a second after the first list, or 2.5 s in the lobby with none
                if (listing.listedAt >= 0f && now - listing.listedAt > 0.5f) break;
                if (inLobbyAt >= 0f && now - inLobbyAt > 2.5f) break;
                yield return null;
            }
        }
        c.RemoveCallbackTarget(listing);
        if (c.State != Photon.Realtime.ClientState.Disconnected)
        {
            c.Disconnect();
        }
        float bye = Time.realtimeSinceStartup + 3f;
        while (c.State != Photon.Realtime.ClientState.Disconnected && Time.realtimeSinceStartup < bye)
        {
            c.Service();
            yield return null;
        }
        // Realtime 4 has no ConnectionHandler for a manually serviced client (the build removes its instance).
        c.LoadBalancingPeer.StopThread();

        int places = NetworkBootstrap.RoomPlaces >= 1 ? NetworkBootstrap.RoomPlaces : 20;
        List<(string name, int players, bool open, bool visible)> rooms = new List<(string name, int players, bool open, bool visible)>();
        foreach (Photon.Realtime.RoomInfo r in listing.rooms.Values)
        {
            if (r == null) continue;
            rooms.Add((r.Name, r.PlayerCount, r.IsOpen, r.IsVisible));
        }
        string picked = Pick(rooms, n, places, leaving, name => NetworkBootstrap.IsGamesPublicRoom(name) && !GillaModeration.KeptOut(name));
        string code = picked != null ? picked.Substring(picked.Length - 5) : null;
        string head = string.Format("[GillaGroupJoin] {0} {1} rooms listed in {2:0.0} s", listing.rooms.Count, NetworkBootstrap.PlaceOf(kind), Time.realtimeSinceStartup - began);
        if (picked != null)
        {
            int players = 0;
            foreach ((string name, int players, bool open, bool visible) r in rooms)
            {
                if (r.name == picked)
                {
                    players = r.players;
                    break;
                }
            }
            Debug.Log(head + string.Format(": {0} has {1}, room for {2}", code, players, n));
        }
        else
        {
            Debug.Log(head + string.Format(" (asked {0}, in the lobby {1}): none with room for {2}", asked, inLobbyAt >= 0f, n));
        }
        if (done != null) done(code);
    }

    // The fullest open, visible room with players, places for n more, not leaving and ok by ok.
    public static string Pick(IEnumerable<(string name, int players, bool open, bool visible)> rooms, int n, int places, string leaving, Func<string, bool> ok)
    {
        string best = null;
        int most = -1;
        foreach ((string name, int players, bool open, bool visible) r in rooms)
        {
            if (!r.open || !r.visible) continue;
            if (r.players < 1 || r.players + n > places) continue;
            if (string.IsNullOrEmpty(r.name)) continue;
            if (!string.IsNullOrEmpty(leaving) && r.name == leaving) continue;
            if (ok != null)
            {
                if (!ok(r.name) || most >= r.players) continue;
            }
            else if (most >= r.players)
            {
                continue;
            }
            best = r.name;
            most = r.players;
        }
        return best;
    }

    // The lobby's room list as it comes (the build's listener on OnRoomListUpdateMsg).
    private sealed class Listing : Photon.Realtime.ILobbyCallbacks
    {
        public Dictionary<string, Photon.Realtime.RoomInfo> rooms;
        public float listedAt;

        public void OnJoinedLobby() { }
        public void OnLeftLobby() { }
        public void OnLobbyStatisticsUpdate(List<Photon.Realtime.TypedLobbyInfo> lobbyStatistics) { }

        public void OnRoomListUpdate(List<Photon.Realtime.RoomInfo> roomList)
        {
            if (roomList != null)
            {
                foreach (Photon.Realtime.RoomInfo r in roomList)
                {
                    if (r == null) continue;
                    if (r.RemovedFromList) rooms.Remove(r.Name);
                    else rooms[r.Name] = r;
                }
            }
            if (listedAt < 0f) listedAt = Time.realtimeSinceStartup;
        }
    }

    // Fusion's app settings as Realtime 4's (as GillaOnline does; its copy is private).
    private static Photon.Realtime.AppSettings ToRealtimeSettings(FusionAppSettings config)
    {
        Photon.Realtime.AppSettings s = new Photon.Realtime.AppSettings();
        s.AppIdRealtime = !string.IsNullOrEmpty(config.AppIdFusion) ? config.AppIdFusion : config.AppIdRealtime;
        s.AppVersion = config.AppVersion;
        s.FixedRegion = config.FixedRegion;
        s.Server = config.Server;
        s.Port = config.Port;
        s.UseNameServer = config.UseNameServer;
        s.Protocol = (ExitGames.Client.Photon.ConnectionProtocol)(int)config.Protocol;
        s.EnableLobbyStatistics = config.EnableLobbyStatistics;
        return s;
    }
}
