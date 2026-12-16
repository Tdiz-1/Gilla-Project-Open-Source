// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (NetworkBootstrap's members; no method bodies survived).
// Rooms: how many places a room has (Places, Taken, KeepsOpen) and keeping a room you're the master
// of shut when it's full or closed (GateRoom); leaving rooms on purpose (Kick, KickFromRoom,
// JoinOwnPublic, LeaveClosedRoom, LeaveBrokenRoom, LeaveIdle / BackFromIdle); going over to another
// lobby when a typed code is its room (Hop); and joining again when a room drops you (WatchForDrop,
// RetryLater, RejoinPublicInstead).
//
// Moderation (Kick, CloseRoom, LeaveClosedRoom...) only does anything when something calls it with the
// moderators' word; nothing in this project does without server data.
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    private const float GateEvery = 2f;
    private const float MostRejoinWait = 60f;
    private const int RejoinByCodeTries = 3;

    private string probeBack;
    private string typedCode;
    private string hopCode;
    private Lobby hopKind;
    private Lobby hopFrom;
    private string hopBack;
    private bool freshPublic;
    private float gateAt;
    private string closedForGood;
    private string gateLogged;
    private string leavingBroken;
    private bool wasIn;
    private bool rejoining;
    private Lobby rejoinKind;
    private string rejoinCode = "";
    private bool rejoinPublic;
    private float rejoinAt;
    private float rejoinWait;
    private int rejoinFails;
    private float idleSince;
    private string lastRoom = "";

    public bool RoomClosedForTest { get; private set; }

    // Whether a room with players in it of places stays open to more.
    public static bool KeepsOpen(int players, int places, bool closedForGood)
    {
        if (closedForGood) return false;
        return places <= 0 || players < places;
    }

    // Players in a room: Fusion's and Photon's counts differ for a moment as players come and go.
    public static int Taken(int fusionPlayers, int photonPlayers)
    {
        return Mathf.Max(fusionPlayers, photonPlayers);
    }

    // The places in a room of this game.
    public static int RoomPlaces
    {
        get
        {
            if (TestRoomSize > 0) return TestRoomSize;
            NetworkProjectConfig config = NetworkProjectConfig.Global;
            int n = config != null && config.Simulation != null ? config.Simulation.PlayerCount : 10;
            return n > 0 ? n : 10;
        }
    }

    // The places of a room Photon says has photonMax (0: no limit there, the game's).
    public static int Places(int photonMax)
    {
        return photonMax > 0 ? photonMax : RoomPlaces;
    }

    public static int PlacesIn(SessionInfo s)
    {
        return s != null && s.IsValid ? Places(s.MaxPlayers) : RoomPlaces;
    }

    // The master keeps its room shut to more players when it's full, or closed for good.
    private void GateRoom()
    {
        if (runner == null || !runner.IsRunning || Joining || !runner.IsSharedModeMasterClient) return;
        float now = Time.unscaledTime;
        if (now < gateAt) return;
        gateAt = now + GateEvery;
        SessionInfo s = runner.SessionInfo;
        if (s == null || !s.IsValid) return;
        string room = s.Name ?? "";
        int places = PlacesIn(s);
        int taken = Taken(runner.ActivePlayers.Count(), s.PlayerCount);
        bool forGood = closedForGood == room || RoomClosedForTest;
        bool open = KeepsOpen(taken, places, forGood);
        try
        {
            if (s.IsOpen != open)
            {
                s.IsOpen = open;
                string said = room + (open ? " open" : " shut");
                if (gateLogged != said)
                {
                    gateLogged = said;
                    Debug.Log(string.Format("[Network] '{0}' {1} ({2} of {3}{4})", room, open ? "open to players again" : "shut to more players", taken, places, forGood ? ", closed" : ""));
                }
            }
            if (forGood && s.IsVisible)
            {
                s.IsVisible = false;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Network] couldn't gate '" + room + "': " + e.Message);
        }
    }

    // A moderator's kick from rooms: out of this one, and in no room after.
    public void Kick()
    {
        if (runner == null || !runner.IsRunning) return;
        Debug.Log("[Network] kicked by a moderator: leaving the room");
        Disconnect("KICKED");
    }

    // A moderator closed a room: shut to everyone once you're its master.
    public void CloseRoom(string room)
    {
        if (string.IsNullOrEmpty(room)) return;
        closedForGood = room;
        if (RoomName == room)
        {
            StartCoroutine(CloseWhenMaster(room));
        }
    }

    private IEnumerator CloseWhenMaster(string room)
    {
        float until = Time.unscaledTime + 30f;
        while (Time.unscaledTime < until && RoomName == room)
        {
            if (runner != null && runner.IsRunning && runner.IsSharedModeMasterClient)
            {
                gateAt = 0f;
                GateRoom();
                Debug.Log("[Network] closed '" + room + "' (a moderator's word)");
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
    }

    // A moderator's kick from this room: leave it and keep away (GillaModeration.KeptOut), to a public room.
    public void KickFromRoom()
    {
        string room = RoomName;
        if (room.Length == 0) return;
        GillaModeration.Avoid(room, 1800f);
        Debug.Log("[Network] taken out of '" + room + "' by a moderator");
        freshPublic = true;
        Join(Kind, "", Look.None);
    }

    // From a private room to a public one of the same lobby.
    public void JoinOwnPublic()
    {
        rejoining = false;
        freshPublic = true;
        Join(Kind, "", Look.None);
    }

    // As the master: the room's out of the public list (a modded client, a broken room...). True when hidden.
    public bool HideRoomIfMaster(string room, string why)
    {
        if (runner == null || !runner.IsRunning || !runner.IsSharedModeMasterClient) return false;
        if (string.IsNullOrEmpty(room) || RoomName != room) return false;
        try
        {
            SessionInfo s = runner.SessionInfo;
            if (s == null || !s.IsValid) return false;
            if (s.IsVisible)
            {
                s.IsVisible = false;
                Debug.Log("[Network] hid '" + room + "' from the public rooms: " + why);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Network] couldn't hide '" + room + "': " + e.Message);
            return false;
        }
    }

    public void LeaveClosedRoom(string room)
    {
        if (string.IsNullOrEmpty(room) || RoomName != room) return;
        StartCoroutine(LeaveClosedRoomSoon(room));
    }

    private IEnumerator LeaveClosedRoomSoon(string room)
    {
        yield return new WaitForSecondsRealtime(2f);
        if (RoomName != room) yield break;
        Debug.Log("[Network] '" + room + "' was closed by a moderator: to a public room");
        GillaModeration.Avoid(room, 1800f);
        freshPublic = true;
        Join(Kind, "", Look.None);
    }

    // A room that doesn't work (its round or scene went wrong): out of it, kept away from for a while,
    // to a fresh public room.
    public static void LeaveBrokenRoom(string room, string why)
    {
        NetworkBootstrap boot = Instance;
        if (boot == null || string.IsNullOrEmpty(room) || boot.leavingBroken == room) return;
        boot.leavingBroken = room;
        boot.StartCoroutine(boot.LeaveBrokenNextFrame(room, why));
    }

    private IEnumerator LeaveBrokenNextFrame(string room, string why)
    {
        yield return null;
        leavingBroken = null;
        if (RoomName != room || Joining) yield break;
        Debug.LogWarning("[Network] leaving '" + room + "', it's broken: " + why);
        GillaModeration.Avoid(room, 300f);
        freshPublic = true;
        Join(Kind, "", Look.None);
    }

    // A typed code that was another lobby's room: you're there now (at its lobby's arrival point).
    // False when that lobby has nowhere to arrive (you go back instead).
    private bool Hop(string code, Lobby to, Lobby from)
    {
        Transform at;
        if (!GillaModeButton.Arrival(to, out at) || at == null)
        {
            return false;
        }
        hopCode = code;
        hopKind = to;
        hopFrom = from;
        hopBack = typedCode;
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        GillaTeleport.To(at.position, at.forward);
        Debug.Log("[Network] over to " + LabelOf(to) + " for '" + code + "'");
        return true;
    }

    private void OnApplicationQuit()
    {
        quitting = true;
        wasIn = false;
        rejoining = false;
    }

    // The first wait before joining a dropped room again: a moment, spread so a room's players don't all come at once.
    private static float FirstRejoin()
    {
        return GillaBackoff.Range(1.5f, 4f);
    }

    // A room you were in went without you leaving it: join it again (its code), or a public room.
    private void WatchForDrop()
    {
        float now = Time.unscaledTime;
        bool running = runner != null && runner.IsRunning;
        if (running && !Joining)
        {
            lastRoom = RoomName;
        }
        if (wasIn && !Joining && !running && !quitting)
        {
            wasIn = false;
            if (GillaCloud.Banned || GillaModeration.Kicked)
            {
                RoomLabel = "OFFLINE";
                return;
            }
            string room = lastRoom ?? "";
            string code = room.StartsWith(Prefix, StringComparison.Ordinal) ? room.Substring(Prefix.Length) : "";
            bool avoided = room.Length > 0 && GillaModeration.Avoided(room);
            rejoining = true;
            rejoinKind = Kind;
            rejoinCode = avoided ? "" : code;
            rejoinPublic = IsGamesPublicRoom(room);
            rejoinFails = 0;
            rejoinWait = FirstRejoin();
            rejoinAt = now + rejoinWait;
            RoomLabel = "RECONNECTING";
            Debug.Log("[Network] the room '" + room + "' dropped you (" + GillaNetWatch.LastWhy + "): joining " + (rejoinCode.Length > 0 ? "it" : "a public room") + " again in " + rejoinWait.ToString("0.0") + " s");
        }
        if (rejoining && !Joining && now >= rejoinAt)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                rejoinAt = now + 2f;
                return;
            }
            if (GillaIdle.Away)
            {
                return;   // back when you are
            }
            rejoinAt = now + MostRejoinWait;   // RetryLater or the join sets it again
            if (rejoinCode.Length > 0)
            {
                nextVisible = rejoinPublic;
                nextMustExist = rejoinPublic;
            }
            Join(rejoinKind, rejoinCode, Look.Before);
        }
    }

    // Joining again didn't work: later, waiting longer each time; a room that won't have you back, a public one.
    private void RetryLater(Lobby kind, string code)
    {
        rejoinFails++;
        rejoining = true;
        rejoinKind = kind;
        if (rejoinFails >= RejoinByCodeTries && !string.IsNullOrEmpty(code))
        {
            RejoinPublicInstead();
            return;
        }
        rejoinCode = code ?? "";
        rejoinWait = Mathf.Min(Mathf.Max(rejoinWait, 1f) * 2f, MostRejoinWait);
        rejoinAt = Time.unscaledTime + GillaBackoff.Spread(rejoinWait, 0.2f);
        Debug.Log("[Network] joining again in " + rejoinWait.ToString("0") + " s");
    }

    public bool Rejoining { get { return rejoining; } }

    // Whether the rejoin goes back to the same room (by its code), not just any public room.
    public bool RejoinsByCode { get { return rejoining && !string.IsNullOrEmpty(rejoinCode); } }

    public void RejoinPublicInstead()
    {
        if (!rejoining) return;
        rejoinCode = "";
        rejoinPublic = true;
        rejoinAt = Mathf.Min(rejoinAt, Time.unscaledTime + 0.5f);
    }

    // Away from the headset for long (GillaIdle): out of the room, so it has a place for someone else.
    public void LeaveIdle()
    {
        if (runner == null || !runner.IsRunning || Joining) return;
        idleSince = Time.unscaledTime;
        rejoinKind = Kind;
        rejoinCode = RoomCode;
        rejoinPublic = IsPublicRoom;
        rejoinFails = 0;
        Debug.Log("[Network] away: leaving '" + RoomName + "' till you're back");
        Disconnect("AWAY");
    }

    // Back from being away: the room you were in (or a public one, if it's gone).
    public void BackFromIdle()
    {
        if (idleSince <= 0f) return;
        idleSince = 0f;
        if (runner != null && runner.IsRunning) return;
        Debug.Log("[Network] back: joining " + (rejoinCode.Length > 0 ? "'" + rejoinCode + "'" : "a public room") + " again");
        rejoining = true;
        rejoinWait = FirstRejoin();
        rejoinAt = Time.unscaledTime;
    }
}
