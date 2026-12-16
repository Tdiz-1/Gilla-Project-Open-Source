// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// A public room with places for a party (NetworkBootstrap.PartyJoin): a short Photon connection of its
// own, like the online count's, into the lobby's room list; the fullest open public room of the game
// with places enough. None, or no list in time: done(null, why), and the party makes its own room.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion.Photon.Realtime;

public partial class GillaOnline
{
    private const float FindGiveUp = 8f;

    private sealed class RoomList : Photon.Realtime.ILobbyCallbacks
    {
        public List<Photon.Realtime.RoomInfo> rooms;
        public bool joined;

        public void OnJoinedLobby() { joined = true; }
        public void OnLeftLobby() { }
        public void OnRoomListUpdate(List<Photon.Realtime.RoomInfo> roomList)
        {
            if (rooms == null) rooms = new List<Photon.Realtime.RoomInfo>();
            foreach (Photon.Realtime.RoomInfo r in roomList)
            {
                rooms.RemoveAll(x => x.Name == r.Name);
                if (!r.RemovedFromList) rooms.Add(r);
            }
        }
        public void OnLobbyStatisticsUpdate(List<Photon.Realtime.TypedLobbyInfo> lobbyStatistics) { }
    }

    // The code of the fullest public room in lobby (rooms named prefix + code) with need places free.
    public void FindRoomFor(string lobby, string prefix, int need, string region, Action<string, string> done)
    {
        if (done == null) return;
        StartCoroutine(Find(lobby, prefix, need, region, done));
    }

    private IEnumerator Find(string lobby, string prefix, int need, string region, Action<string, string> done)
    {
        if (NetworkBootstrap.ShiftAuthNeeded)
        {
            done(null, "no list without a ticket");
            yield break;
        }
        FusionAppSettings config = PhotonAppSettings.Global.AppSettings.GetCopy();
        Photon.Realtime.AppSettings settings = ToRealtimeSettings(config);
        if (!string.IsNullOrEmpty(region))
        {
            settings.FixedRegion = region;
        }
        Photon.Realtime.LoadBalancingClient c = new Photon.Realtime.LoadBalancingClient(settings.Protocol);
        RoomList list = new RoomList();
        c.AddCallbackTarget(list);
        string why = null;
        if (!c.ConnectUsingSettings(settings))
        {
            done(null, "couldn't connect for the room list");
            yield break;
        }
        float until = Time.realtimeSinceStartup + FindGiveUp;
        bool asked = false;
        while (Time.realtimeSinceStartup < until && c.State != Photon.Realtime.ClientState.Disconnected && list.rooms == null)
        {
            c.Service();
            if (!asked && c.State == Photon.Realtime.ClientState.ConnectedToMasterServer)
            {
                asked = c.OpJoinLobby(new Photon.Realtime.TypedLobby(lobby, Photon.Realtime.LobbyType.Default));
            }
            yield return null;
        }
        // a moment more for the rest of the list
        float more = Time.realtimeSinceStartup + 0.5f;
        while (list.rooms != null && Time.realtimeSinceStartup < more && c.State != Photon.Realtime.ClientState.Disconnected)
        {
            c.Service();
            yield return null;
        }
        if (list.rooms == null)
        {
            why = asked ? "no room list in time" : "never on the master server: " + c.DisconnectedCause;
        }
        c.RemoveCallbackTarget(list);
        if (c.State != Photon.Realtime.ClientState.Disconnected)
        {
            c.Disconnect();
        }
        float bye = Time.realtimeSinceStartup + 2f;
        while (c.State != Photon.Realtime.ClientState.Disconnected && Time.realtimeSinceStartup < bye)
        {
            c.Service();
            yield return null;
        }
        c.LoadBalancingPeer.StopThread();
        if (list.rooms == null)
        {
            done(null, why);
            yield break;
        }
        Photon.Realtime.RoomInfo best = null;
        foreach (Photon.Realtime.RoomInfo r in list.rooms)
        {
            if (r == null || !r.IsOpen || !r.IsVisible || r.Name == null) continue;
            if (!r.Name.StartsWith(prefix, StringComparison.Ordinal) || !NetworkBootstrap.IsGamesPublicRoom(r.Name)) continue;
            if (GillaModeration.KeptOut != null && GillaModeration.KeptOut(r.Name)) continue;
            int free = NetworkBootstrap.Places(r.MaxPlayers) - r.PlayerCount;
            if (free < need) continue;
            if (best == null || r.PlayerCount > best.PlayerCount) best = r;
        }
        if (best == null)
        {
            done(null, list.rooms.Count + " rooms listed, none with " + need + " places");
            yield break;
        }
        done(best.Name.Substring(prefix.Length), best.PlayerCount + " of " + NetworkBootstrap.Places(best.MaxPlayers) + " there");
    }
}
