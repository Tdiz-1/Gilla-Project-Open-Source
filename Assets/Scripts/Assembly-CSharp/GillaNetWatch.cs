// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Watches NetworkBootstrap's runner from the side (its callbacks) and writes down why rooms end:
// how long you were in, who was the master client, whether the room was full, whether you lost the
// connection or the master went. LastWhy is the last room's ending in words, for the debug pages
// and the offline report. A room that keeps dropping you, or that was full, is avoided for a while
// (GillaModeration.Avoid) by anything that picks rooms. It changes nothing about the room itself.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Fusion;
using Fusion.Sockets;

public class GillaNetWatch : MonoBehaviour, INetworkRunnerCallbacks
{
    private const float MasterLookEvery = 2f;
    private const float DropWindow = 600f;     // drops counted over the last 10 minutes
    private const int DropsToAvoid = 3;
    private const float AvoidDropping = 300f;
    private const float AvoidFull = 120f;

    public static string LastWhy { get; private set; } = "";

    private int reported;
    private float joinedAt;
    private string lost;
    private string failed;
    private readonly HashSet<PlayerRef> inRoom = new HashSet<PlayerRef>();
    private static readonly Dictionary<string, List<float>> droppedBy = new Dictionary<string, List<float>>();
    private NetworkRunner watched;
    private string masterUid = "";
    private PlayerRef master = PlayerRef.None;
    private string roomName = "";
    private float masterLookAt;
    private bool ended;
    private int seen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        LastWhy = "";
        droppedBy.Clear();
    }

    private void Update()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        NetworkRunner runner = boot != null ? boot.Runner : null;
        if (runner != watched)
        {
            if (watched != null) watched.RemoveCallbacks(this);
            watched = runner;
            ended = false;
            lost = null;
            failed = null;
            inRoom.Clear();
            seen = 0;
            roomName = "";
            masterUid = "";
            master = PlayerRef.None;
            joinedAt = Time.unscaledTime;
            if (runner != null) runner.AddCallbacks(this);
        }
        if (runner == null || !runner.IsRunning || ended) return;
        if (runner.SessionInfo != null && runner.SessionInfo.IsValid)
        {
            roomName = runner.SessionInfo.Name ?? roomName;
            seen = Mathf.Max(seen, runner.SessionInfo.PlayerCount);
        }
        if (Time.unscaledTime >= masterLookAt)
        {
            masterLookAt = Time.unscaledTime + MasterLookEvery;
            master = GillaNetGuard.Master(runner);
            if (!master.IsNone)
            {
                string uid = null;
                try { uid = runner.GetPlayerUserId(master); } catch (Exception) { }
                if (!string.IsNullOrEmpty(uid)) masterUid = uid;
            }
        }
    }

    private void OnDestroy()
    {
        if (watched != null) watched.RemoveCallbacks(this);
        watched = null;
    }

    void INetworkRunnerCallbacks.OnConnectedToServer(NetworkRunner runner)
    {
        joinedAt = Time.unscaledTime;
        lost = null;
        failed = null;
    }

    void INetworkRunnerCallbacks.OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
    {
        lost = Words(reason.ToString());
    }

    void INetworkRunnerCallbacks.OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
    {
        failed = Words(reason.ToString());
    }

    void INetworkRunnerCallbacks.OnShutdown(NetworkRunner runner, ShutdownReason reason)
    {
        if (runner != watched || ended) return;
        ended = true;
        float secs = Time.unscaledTime - joinedAt;
        string room = string.IsNullOrEmpty(roomName) ? "?" : roomName;
        string why = reason == ShutdownReason.Ok ? "left" : Words(reason.ToString());
        if (!string.IsNullOrEmpty(lost)) why += ", lost the connection: " + lost;
        if (!string.IsNullOrEmpty(failed)) why += ", couldn't connect: " + failed;
        LastWhy = why;
        if (reason == ShutdownReason.Ok) return;   // you (or the game) left: nothing went wrong
        Debug.Log(string.Format("[GillaNetWatch] room '{0}' ended after {1:0} s: {2} ({3}, {4} seen)", room, secs, why, Host(runner), seen));
        if (FullRoomDrop(reason, secs, seen))
        {
            RoomWasFull(room);
        }
        else if (!string.IsNullOrEmpty(lost) || reason == ShutdownReason.DisconnectedByPluginLogic || reason == ShutdownReason.PhotonCloudTimeout || reason == ShutdownReason.ConnectionTimeout)
        {
            NoteDrop(room);
        }
    }

    private void ReportMasterDrop(string room, float secs, string detail)
    {
        reported++;
        if (reported <= 5)
        {
            Debug.Log(string.Format("[GillaNetWatch] the master client of '{0}' went {1:0} s in: {2}", room, secs, detail));
        }
    }

    // GameIsFull -> "game is full".
    private static string Words(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        StringBuilder sb = new StringBuilder(name.Length + 8);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && !char.IsUpper(name[i - 1])) sb.Append(' ');
                sb.Append(char.ToLowerInvariant(c));
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    void INetworkRunnerCallbacks.OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    void INetworkRunnerCallbacks.OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }

    void INetworkRunnerCallbacks.OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        inRoom.Add(player);
        seen = Mathf.Max(seen, inRoom.Count);
    }

    void INetworkRunnerCallbacks.OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        inRoom.Remove(player);
        GillaPeerCheck.Left(player);
        if (player == master && player != runner.LocalPlayer)
        {
            ReportMasterDrop(string.IsNullOrEmpty(roomName) ? "?" : roomName, Time.unscaledTime - joinedAt, masterUid.Length > 0 ? "user " + masterUid : "player " + player.PlayerId);
            master = PlayerRef.None;
            masterLookAt = 0f;
        }
    }

    private string Host(NetworkRunner runner)
    {
        string region = runner != null && runner.SessionInfo != null && runner.SessionInfo.IsValid ? runner.SessionInfo.Region : "";
        string m = master.IsNone ? "no master" : (runner != null && master == runner.LocalPlayer ? "you were master" : "master " + (masterUid.Length > 0 ? masterUid : master.PlayerId.ToString()));
        return (string.IsNullOrEmpty(region) ? "" : "region " + region + ", ") + m;
    }

    // Whether the room threw you out for being full (Photon says so, or it was over at once with
    // the room at its places).
    public static bool FullRoomDrop(ShutdownReason reason, float secs, int seen)
    {
        if (reason == ShutdownReason.GameIsFull) return true;
        return reason == ShutdownReason.DisconnectedByPluginLogic && secs < 10f && seen >= 10;
    }

    private static void RoomWasFull(string room)
    {
        NetworkBootstrap.FullRoomsMet++;
        GillaModeration.Avoid(room, AvoidFull);
    }

    private static void NoteDrop(string room)
    {
        float now = Time.unscaledTime;
        List<float> times;
        if (!droppedBy.TryGetValue(room, out times))
        {
            if (droppedBy.Count > 64) droppedBy.Clear();
            times = new List<float>();
            droppedBy[room] = times;
        }
        times.RemoveAll(t => now - t > DropWindow);
        times.Add(now);
        if (times.Count >= DropsToAvoid)
        {
            Debug.Log("[GillaNetWatch] '" + room + "' dropped you " + times.Count + " times in 10 minutes: avoiding it for a while");
            GillaModeration.Avoid(room, AvoidDropping);
            times.Clear();
        }
    }

    void INetworkRunnerCallbacks.OnInput(NetworkRunner runner, NetworkInput input) { }
    void INetworkRunnerCallbacks.OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    void INetworkRunnerCallbacks.OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    void INetworkRunnerCallbacks.OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    void INetworkRunnerCallbacks.OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    void INetworkRunnerCallbacks.OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    void INetworkRunnerCallbacks.OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    void INetworkRunnerCallbacks.OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    void INetworkRunnerCallbacks.OnSceneLoadDone(NetworkRunner runner) { }
    void INetworkRunnerCallbacks.OnSceneLoadStart(NetworkRunner runner) { }
    void INetworkRunnerCallbacks.OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
}
