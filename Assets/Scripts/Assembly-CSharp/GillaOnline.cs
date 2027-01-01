// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (on this project's older Photon Realtime: LoadBalancingClient
// where the build has RealtimeClient). How many play Gilla now: a room's master client looks every
// minute with a short Photon connection of its own (lobby stats), tells the room ("online"), and now
// and then keeps the count by game mode in the cloud (ReportModes, CloudScript "OnlineReport").
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Fusion;
using Fusion.Photon.Realtime;
using ExitGames.Client.Photon;
using Photon.Realtime;

public partial class GillaOnline : MonoBehaviour
{
    public const string Property = "online";
    public const float Every = 60;
    public const float Soonest = 15;
    private const float GiveUp = 15;
    private float nextLook;
    private float lastLook = -999f;
    private bool looking;
    private NetworkRunner roomOf;
    private Photon.Realtime.LoadBalancingClient client; /* ? */
    private const float Fresh = 120;
    private static int lastCount = -1;
    private static float lastCountAt = -999f;
    private static readonly FieldInfo CloudField = typeof(NetworkRunner).GetField("_cloudServices", BindingFlags.Instance | BindingFlags.NonPublic);

    public static string LastLook { get; private set; } = "";
    public static string TellReply { get; private set; } = "";

    private static NetworkRunner BootRunner(NetworkBootstrap boot)
    {
        return boot != null ? boot.Runner : null;
    }

    public static int Total
    {
        get
        {
            NetworkRunner runner = null;
            if (NetworkBootstrap.Instance != null)
            {
                runner = BootRunner(NetworkBootstrap.Instance); /* ? */
            }
            bool stale;
            if (lastCount < 0)
            {
                stale = true;
            }
            else
            {
                stale = 120f <= Time.unscaledTime - lastCountAt;
            }
            if (!(runner == null))
            {
                if (runner.IsRunning && runner.SessionInfo != null)
                {
                    int players = runner.SessionInfo.PlayerCount;
                    int told = Told(runner);
                    if (told >= 0)
                    {
                        lastCount = told;
                        lastCountAt = Time.unscaledTime;
                        return Mathf.Max(told, players);
                    }
                    if (stale)
                    {
                        return players;
                    }
                    if (players < lastCount)
                    {
                        return lastCount;
                    }
                    return players;
                }
            }
            return stale ? 0 : lastCount;
        }
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Forget()
    {
        lastCount = -1;
        lastCountAt = -999f;
    }

    public static int Told(NetworkRunner runner)
    {
        SessionProperty value = null;
        if (runner != null)
        {
            if (runner.SessionInfo != null && runner.SessionInfo.Properties != null
                && runner.SessionInfo.Properties.TryGetValue("online", out value)
                && value != null && value.IsInt)
            {
                return (int)value;
            }
        }
        return -1;
    }

    private void Update()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = null;
        if (boot != null)
        {
            runner = BootRunner(boot); /* ? */
        }
        if (!looking)
        {
            if (!(runner == null))
            {
                if (runner.IsRunning)
                {
                    if (boot.Settled && runner.IsSharedModeMasterClient)
                    {
                        if (runner != roomOf)
                        {
                            roomOf = runner;
                            nextLook = Mathf.Min(nextLook, lastLook + 15f);
                        }
                        if (nextLook <= Time.unscaledTime)
                        {
                            nextLook = Time.unscaledTime + 60f;
                            StartCoroutine(Look(runner));
                            return;
                        }
                    }
                }
            }
        }
    }

    private static Photon.Realtime.AppSettings ToRealtimeSettings(FusionAppSettings config) /* ? */
    {
        Photon.Realtime.AppSettings s = new Photon.Realtime.AppSettings();
        // Fusion's rooms live under the Fusion App ID (the Realtime one is usually empty in a Fusion project).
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

    private IEnumerator Look(NetworkRunner runner)
    {
        string refused = null;
        ByMode modes = null;
        int lobbies = 0;
        int lobbyCount = 0;
        int appStats = 0;
        Photon.Realtime.LoadBalancingClient c = null; /* ? */

        looking = true;
        lastLook = Time.unscaledTime;
        float began = Time.realtimeSinceStartup;

        FusionAppSettings config = PhotonAppSettings.Global.AppSettings.GetCopy();
        Photon.Realtime.AppSettings settings = ToRealtimeSettings(config); /* ? */
        c = new Photon.Realtime.LoadBalancingClient(settings.Protocol); /* ? */
        client = c;
        refused = null;
        appStats = -1;
        lobbies = -1;
        lobbyCount = 0;
        c.OpResponseReceived += (OperationResponse response) =>
        {
            if (response.OperationCode == 221)
            {
                if (response.ReturnCode != 0)
                {
                    refused = response.ReturnCode.ToString() + " " + response.DebugMessage;
                    return;
                }
                int[] counts = response[229] as int[];
                if (counts == null)
                {
                    lobbies = 0;
                }
                else
                {
                    int sum = 0;
                    for (int i = 0; i < counts.Length; i++)
                    {
                        sum += counts[i];
                    }
                    lobbies = sum;
                    lobbyCount = counts.Length;
                    // Per lobby: its name (213), players (229) and rooms (228), counted by game mode.
                    modes = ByMode.Of(response[213] as string[], counts, response[228] as int[]);
                }
            }
        };
        c.EventReceived += (EventData e) =>
        {
            if (e.Code == 226)
            {
                appStats = c.PlayersInRoomsCount;
            }
        };
        if (!c.ConnectUsingSettings(settings))
        {
            client = null;
            Finish("couldn't start a connection");
            yield break;
        }

        float until = Time.realtimeSinceStartup + 15f;
        float onMaster = -1f;
        bool asked = false;

        while (lobbies < 0 && Time.realtimeSinceStartup < until && c.State != Photon.Realtime.ClientState.Disconnected)
        {
            c.Service();
            if (!asked && c.State == Photon.Realtime.ClientState.ConnectedToMasterServer)
            {
                onMaster = Time.realtimeSinceStartup - began;
                asked = c.LoadBalancingPeer.SendOperation(221, new Dictionary<byte, object>(), SendOptions.SendReliable); /* ? */
            }
            if (refused != null && appStats >= 0)
            {
                break;
            }
            yield return null;
        }

        Photon.Realtime.DisconnectCause cause = c.DisconnectedCause;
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

        // Realtime 4's LoadBalancingClient has no Handler; no ConnectionHandler is created for a manually serviced client.
        c.LoadBalancingPeer.StopThread(); /* ? */
        client = null;

        int count = lobbies;
        if (count >= 0 || (count = appStats) >= 0)
        {
            lastCount = count;
            lastCountAt = Time.unscaledTime;
            if (modes != null) ReportModes(modes);
        }

        string timing = string.Format("{0:0.0} s", Time.realtimeSinceStartup - began);
        string masterPart = "";
        if (0f <= onMaster)
        {
            masterPart = string.Format(", on the master server at {0:0.0} s", onMaster);
        }
        timing = timing + masterPart;

        if (count < 0)
        {
            string refusedPart = "";
            if (refused != null)
            {
                refusedPart = "lobby stats refused: " + refused + ", ";
            }
            string askedPart = "asked";
            if (!asked)
            {
                askedPart = "never on the master server: " + cause.ToString();
            }
            Finish(string.Concat(new string[] { "no count (", refusedPart, askedPart, ", ", timing, ")" }));
            yield break;
        }

        string note;
        if (runner != null && runner.IsRunning && runner.IsSharedModeMasterClient && runner.SessionInfo != null
            && NetworkBootstrap.Instance /* ? */ != null && BootRunner(NetworkBootstrap.Instance) /* ? */ == runner)
        {
            if (Told(runner) == count)
            {
                note = ", as the room was told already";
            }
            else
            {
                note = Tell(runner, count) ? "" : ", not told: no way to the room's Photon client";
            }
        }
        else
        {
            note = ", not told: the room's been left or has a new master";
        }

        string lobbyText;
        if (lobbies < 0)
        {
            lobbyText = refused != null ? refused : "none";
        }
        else
        {
            lobbyText = lobbies.ToString() + " in " + lobbyCount.ToString() + " lobbies";
        }
        string appText = "none yet";
        if (appStats >= 0)
        {
            appText = appStats.ToString();
        }
        Finish(string.Format("{0} in rooms (lobby stats: {1}, app stats: {2}; {3}){4}", new object[] { count, lobbyText, appText, timing, note }));
    }

    private static bool Tell(NetworkRunner runner, int count)
    {
        Photon.Realtime.LoadBalancingClient client = RoomClient(runner); /* ? */
        if (client == null || client.CurrentRoom /* ? */ == null)
        {
            return false;
        }
        Photon.Realtime.Room room = client.CurrentRoom; /* ? */
        Action<OperationResponse> answer = null;
        answer = (OperationResponse r) =>
        {
            if (r.OperationCode != 252)
            {
                return;
            }
            client.OpResponseReceived -= answer;
            string reply = "accepted";
            if (r.ReturnCode != 0)
            {
                reply = r.ReturnCode.ToString() + " " + r.DebugMessage;
            }
            TellReply = reply;
        };
        client.OpResponseReceived += answer;
        TellReply = "sent";
        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable();
        props.Add("online", count);
        if (room.SetCustomProperties(props) /* ? */)
        {
            return true;
        }
        client.OpResponseReceived -= answer;
        TellReply = "not sent";
        return false;
    }

    // One custom property of the room the runner is in, through its own Photon client.
    public static bool PutOnRoom(NetworkRunner runner, string key, int value)
    {
        Photon.Realtime.LoadBalancingClient c = RoomClient(runner);
        if (c == null || c.CurrentRoom == null) return false;
        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable();
        props.Add(key, value);
        return c.CurrentRoom.SetCustomProperties(props);
    }

    // The players by game mode, kept in the cloud (CloudScript "OnlineReport"). Every room's master
    // counts, so each sends only 1 time in "rooms" (at random), and never from the editor.
    private static void ReportModes(ByMode m)
    {
        if (Application.isEditor) return;
        if (m.rooms > 1 && UnityEngine.Random.value >= 1.0 / m.rooms) return;
        Dictionary<string, object> args = new Dictionary<string, object>();
        args.Add("regular", m.regular);
        args.Add("monster", m.monster);
        args.Add("splash", m.splash);
        args.Add("sandbox", m.sandbox);
        args.Add("pvp", m.pvp);
        args.Add("other", m.other);
        args.Add("older", m.older);
        args.Add("rooms", m.rooms);
        if (GillaPhotonVersion.BuildCode > 0) args.Add("build", GillaPhotonVersion.BuildCode);
        GillaCloud.FlushBoundsRipple("OnlineReport", args, _ => { }, said => Debug.Log("[GillaOnline] the modes' count wasn't kept: " + said));
    }

    // Players counted by game mode from the lobby stats (lobby names hold the kind's code).
    public class ByMode
    {
        public int regular;
        public int monster;
        public int splash;
        public int sandbox;
        public int pvp;
        public int other;
        public int older;   // in lobbies of another network version
        public int rooms;
        private static readonly System.Text.RegularExpressions.Regex Version = new System.Text.RegularExpressions.Regex("-v(\\d+)-");

        public static ByMode Of(string[] names, int[] peers, int[] games)
        {
            ByMode m = new ByMode();
            if (peers == null) return m;
            for (int i = 0; i < peers.Length; i++)
            {
                string name = names != null && i < names.Length ? names[i] ?? "" : "";
                int p = peers[i];
                if (games != null && i < games.Length) m.rooms += games[i];
                if (name.Contains("-" + NetworkBootstrap.KindCode(NetworkBootstrap.Lobby.Monster) + "-")) m.monster += p;
                else if (name.Contains("-" + NetworkBootstrap.KindCode(NetworkBootstrap.Lobby.Splash) + "-")) m.splash += p;
                else if (name.Contains("-" + NetworkBootstrap.KindCode(NetworkBootstrap.Lobby.Sandbox) + "-")) m.sandbox += p;
                else if (name.Contains("-" + NetworkBootstrap.KindCode((NetworkBootstrap.Lobby)4) + "-")) m.pvp += p;
                else if (name.StartsWith("Gilla") && name.EndsWith("-lobby")) m.regular += p;
                else m.other += p;
                System.Text.RegularExpressions.Match v = Version.Match(name);
                if (v.Success && v.Groups[1].Value != NetworkBootstrap.NetVersion.ToString()) m.older += p;
            }
            return m;
        }
    }

    private static Photon.Realtime.LoadBalancingClient RoomClient(NetworkRunner runner)
    {
        if (CloudField != null)
        {
            if (runner != null)
            {
                object cloud = CloudField.GetValue(runner);
                if (cloud != null)
                {
                    PropertyInfo communicatorProp = cloud.GetType().GetProperty("Communicator", BindingFlags.Instance | BindingFlags.Public);
                    if (communicatorProp == null)
                    {
                        return null;
                    }
                    object communicator = communicatorProp.GetValue(cloud);
                    if (communicator != null)
                    {
                        PropertyInfo clientProp = communicator.GetType().GetProperty("Client", BindingFlags.Instance | BindingFlags.Public);
                        if (clientProp == null)
                        {
                            return null;
                        }
                        return clientProp.GetValue(communicator) as Photon.Realtime.LoadBalancingClient; /* ? */
                    }
                }
            }
        }
        return null;
    }

    private void Finish(string what)
    {
        bool changed = what != LastLook;
        LastLook = what;
        looking = false;
        if (changed)
        {
            Debug.Log("[Online] " + what);
            return;
        }
    }

    private void OnDestroy()
    {
        if (client == null)
        {
            return;
        }
        if (client.IsConnected)
        {
            client.Disconnect();
        }
        // Realtime 4's LoadBalancingClient has no Handler; stop the peer's background thread instead.
        client.LoadBalancingPeer.StopThread(); /* ? */
        client = null;
    }
}
