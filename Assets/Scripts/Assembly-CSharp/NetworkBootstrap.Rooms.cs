// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3). Rooms: how many places a room has (Places, Taken,
// KeepsOpen) and, as its master, keeping a room shut to anyone new while it's full or closed (GateRoom), and
// out of the public list while its places are held for a party (GatePartyPlaces, GateForParty, TrackAsks);
// leaving rooms on purpose (Kick, KickFromRoom, JoinOwnPublic, CloseRoom, LeaveClosedRoom,
// LeaveIdle / BackFromIdle); and getting back into a room that dropped you (WatchForDrop, RetryLater,
// RejoinPublicInstead).
//  - Moderation (Kick, CloseRoom, LeaveClosedRoom...) only does anything when the moderators' word calls it.
// OPEN SOURCE: no sign-in: nothing here turns a player away for a missing sign-in, ticket, entitlement or pass.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    // RECOVERY: unsure — the build's gate interval is a float constant read as 0.1 s.
    private const float GateEvery = 0.1f;
    private const float MostRejoinWait = 60f;
    // How long a room's last master has to be its master before a hidden room is shown again (GatePartyPlaces).
    private const float MasterSettles = 3f;
    // How long a player's ask to hold places counts (HeldBy).
    private const float AskLasts = 45f;

    private string probeBack;
    private string typedCode;
    private string hopCode;
    private Lobby hopKind;
    private Lobby hopFrom;
    private string hopBack;
    private bool freshPublic;
    private float gateAt;
    private string gateLogged;
    // The room a moderator closed while you were its master (shut to anyone new for good).
    private string closedForGood;
    private bool wasIn;
    private bool rejoining;
    private Lobby rejoinKind;
    private string rejoinCode = "";
    private bool rejoinPublic;
    private float rejoinAt;
    private float rejoinWait = 2f;
    private int rejoinFails;
    // When you were last seen in no room with nothing trying to get you into one (-1: not now).
    private float strandedSince = -1f;
    // Since when you've been this room's master (-1: you aren't).
    private float masterSince = -1f;
    private string masterOf = "";
    // The room you hid from the public list while its places are held for a party.
    private string hiddenForParty = "";
    // Players' asks to hold places (NetworkApe.PlacesAsked), since when, in this room.
    private string askedRoom = "";
    private readonly Dictionary<PlayerRef, float> askedSince = new Dictionary<PlayerRef, float>();

    // Whether a room with players in it of places stays open to more.
    public static bool KeepsOpen(int players, int places, bool closedForGood)
    {
        if (closedForGood) return false;
        return places < 1 || players < places;
    }

    // Players in a room: Fusion's and Photon's counts differ for a moment as players come and go.
    public static int Taken(int fusionPlayers, int photonPlayers)
    {
        return Mathf.Max(fusionPlayers, photonPlayers);
    }

    // The places in a room of this game (0: Fusion's config has none).
    public static int RoomPlaces
    {
        get
        {
            if (TestRoomSize > 0) return TestRoomSize;
            NetworkProjectConfig config = NetworkProjectConfig.Global;
            return config != null && config.Simulation != null ? config.Simulation.PlayerCount : 0;
        }
    }

    // The places of a room Photon says has photonMax: the fewer of Photon's and the game's.
    public static int Places(int photonMax)
    {
        int wave = RoomPlaces;
        if (photonMax < 1 || wave < 1) return photonMax;
        return Mathf.Min(wave, photonMax);
    }

    public static int PlacesIn(SessionInfo s)
    {
        return s == null ? 0 : Places(s.MaxPlayers);
    }

    // What a room's places say for a party: hide it (its places are held for a party coming in and the rest
    // are taken), show it again (it was hidden for that and you've been its master a moment), or leave it.
    public static PlacesGate GateForParty(bool visible, bool marked, int taken, int held, int places, bool closed, bool settled)
    {
        if (places < 1 || closed) return PlacesGate.Leave;
        if (held >= 1 && (visible || marked) && taken + held >= places)
        {
            return visible ? PlacesGate.Hide : PlacesGate.Leave;
        }
        return marked && settled ? PlacesGate.Show : PlacesGate.Leave;
    }

    // The places held for a player's party: what they asked (at most 4) while the ask is fresh.
    public static int HeldBy(int places, float first, float now)
    {
        return now - first < AskLasts ? Mathf.Max(0, Mathf.Min(places, 4)) : 0;
    }

    // The places held in room for parties coming in: each player's ask, counted from when it was first seen.
    // RECOVERY: unsure — the ape's player is taken to be its input authority.
    private int TrackAsks(string room, float now)
    {
        if (room != askedRoom)
        {
            askedSince.Clear();
            askedRoom = room;
        }
        int total = 0;
        List<NetworkApe> all = NetworkApe.All;
        if (all == null) return 0;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe ape = all[i];
            if (ape == null || ape.Object == null) continue;
            int asked = ape.PlacesAsked;
            if (asked < 1) continue;
            PlayerRef player = ape.Object.InputAuthority;
            float first;
            if (!askedSince.TryGetValue(player, out first))
            {
                first = now;
                askedSince[player] = now;
            }
            total += HeldBy(asked, first, now);
        }
        return total;
    }

    // As the room's master: shut to anyone new while it's full (or closed by a moderator), open again when not.
    private void GateRoom()
    {
        float now = Time.unscaledTime;
        if (now < gateAt) return;
        gateAt = now + GateEvery;
        if (runner == null || !runner.IsRunning) return;
        SessionInfo s = runner.SessionInfo;
        if (s == null || !s.IsValid) return;
        string room = s.Name ?? "";
        int places = RoomPlaces;
        if (room != gateLogged)
        {
            gateLogged = room;
            Debug.Log(string.Format("[Network] '{0}': {1} places in Fusion, {2} in Photon's room", room, places, s.MaxPlayers));
        }
        int held = TrackAsks(room, now);
        if (!runner.IsSharedModeMasterClient)
        {
            masterSince = -1f;
            return;
        }
        if (masterSince < 0f || masterOf != room)
        {
            masterSince = now;
            masterOf = room;
        }
        int active = runner.ActivePlayers.Count();
        int taken = Taken(active, s.PlayerCount);
        bool closed = room.Length >= 1 && room == closedForGood;
        GatePartyPlaces(s, room, taken, held, places, closed);
        bool open;
        if (closed)
        {
            if (!s.IsOpen) return;
            open = false;
        }
        else
        {
            open = KeepsOpen(taken, places, false);
            if (open == s.IsOpen) return;
        }
        s.IsOpen = open;
        if (open)
        {
            Debug.Log(string.Format("[Network] '{0}' open to anyone new again ({1} of {2})", room, taken, places));
        }
        else
        {
            string coming = s.PlayerCount > active ? string.Format(", {0} still coming in", taken - active) : "";
            Debug.Log(string.Format("[Network] '{0}' closed to anyone new while it's full ({1} of {2}{3})", room, taken, places, coming));
        }
    }

    // As the room's master: out of the public list while places are held for a party on its way in (the
    // room's "held" mark says so to the next master), back in when they aren't.
    private void GatePartyPlaces(SessionInfo s, string room, int taken, int held, int places, bool closed)
    {
        float now = Time.unscaledTime;
        if (hiddenForParty.Length > 0 && hiddenForParty != room)
        {
            hiddenForParty = "";
        }
        bool marked = Marked(s);
        bool settled = masterSince >= 0f && now - masterSince >= MasterSettles;
        PlacesGate gate = GateForParty(s.IsVisible, marked, taken, held, places, closed, settled);
        if (gate == PlacesGate.Hide)
        {
            if (!Mark(room, 1)) return;
            s.IsVisible = false;
            hiddenForParty = room;
            Debug.Log(string.Format("[Network] '{0}' kept out of the public rooms: {1} of its places held for a party on its way in ({2} of {3} taken)", room, held, taken, places));
        }
        else if (gate == PlacesGate.Show)
        {
            s.IsVisible = true;
            hiddenForParty = "";
            Debug.Log("[Network] '" + room + "' is in the public rooms again (" + (held > 0 ? string.Format("{0} places held, {1} of {2} taken", held, taken, places) : "no places held for a party") + ")");
            if (marked) Mark(room, 0);
        }
    }

    // A moderator's kick from rooms: out of this one, and in no room after.
    public void Kick()
    {
        Debug.LogWarning("[Network] kicked by a moderator: out of the room");
        RoomLabel = "KICKED";
        if (runner != null && runner.IsRunning)
        {
            runner.Shutdown(true, ShutdownReason.Ok, false);
        }
        if (voice != null && mic != null)
        {
            mic.Restart();
        }
    }

    // A moderator's kick from this room: on to another room.
    public void KickFromRoom()
    {
        Debug.LogWarning("[Network] kicked from '" + RoomName + "' by a moderator: on to another room");
        Ask(Kind, "", false);
    }

    // From a private room to a public one of the same lobby.
    // RECOVERY: unsure — the build also notes whether you left a particular room here (two fields nothing in
    // the project reads); left out.
    public void JoinOwnPublic()
    {
        freshPublic = true;
        Ask(Kind, "", false);
    }

    // A moderator closed a room (CLOSE LOBBY): shut to anyone new once you're its master (20 s at most).
    public void CloseRoom(string room)
    {
        if (string.IsNullOrEmpty(room)) return;
        StartCoroutine(CloseWhenMaster(room));
    }

    private IEnumerator CloseWhenMaster(string room)
    {
        float since = Time.realtimeSinceStartup;
        float until = since + 20f;
        while (Time.realtimeSinceStartup - until < 0f)
        {
            if (runner != null && runner.IsRunning && RoomName == room && runner.IsSharedModeMasterClient)
            {
                SessionInfo s = runner.SessionInfo;
                if (s != null && s.IsValid)
                {
                    closedForGood = room;
                    s.IsOpen = false;
                    Debug.Log("[Network] '" + room + "' closed to anyone new (a moderator's CLOSE LOBBY)");
                    yield break;
                }
            }
            yield return null;
        }
        Debug.LogWarning(string.Format("[Network] '{0}' not closed: never its master client in {1} s (someone the moderator couldn't kick is still in it)", room, 20));
    }

    // As the master: the room's out of the public list and shut to anyone new. True when it was.
    public bool HideRoomIfMaster(string room, string why)
    {
        if (runner == null || !runner.IsRunning) return false;
        if (string.IsNullOrEmpty(room) || RoomName != room) return false;
        if (!runner.IsSharedModeMasterClient) return false;
        SessionInfo s = runner.SessionInfo;
        if (s == null || !s.IsValid) return false;
        closedForGood = room;
        s.IsOpen = false;
        s.IsVisible = false;
        Debug.LogWarning("[Network] '" + room + "': " + why + ": hidden from the public rooms and closed to anyone new (you're its master)");
        return true;
    }

    // A moderator closed the code of the room you're in: hidden (if you're its master), then on to another room.
    public void LeaveClosedRoom(string room)
    {
        StartCoroutine(LeaveClosedRoomSoon(room));
    }

    private IEnumerator LeaveClosedRoomSoon(string room)
    {
        if (HideRoomIfMaster(room, "its code was closed"))
        {
            yield return new WaitForSecondsRealtime(0.5f);
        }
        if (RoomName != room) yield break;
        KickFromRoom();
    }

    // A typed code that was another lobby's room: you're there now (at its lobby's arrival point).
    // False when that lobby has nowhere to arrive (you go back instead).
    // RECOVERY: kept for project callers (not in build): the build's own "hop" logs that no one's brought the
    // room to this lobby and joins back where you were, and its join flow (NetworkBootstrap.cs) differs.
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
    }

    // The first wait before joining a dropped room again: a moment, spread so a room's players don't all come at once.
    private static float FirstRejoin()
    {
        return GillaBackoff.Range(1f, 4f);
    }

    // Each frame: a join that hangs is let go of; a room that went without you leaving it is joined again
    // (waiting longer each time it doesn't take); in no room with nothing trying, a join is tried after 15 s.
    private void WatchForDrop()
    {
        float now = Time.unscaledTime;
        if (Joining && !quitting && joiningSince >= 0f && now - joiningSince > 180f)
        {
            Debug.LogWarning(string.Format("[Network] the join to {0} has held on for over {1:0} s: let go of, and tried again", string.IsNullOrEmpty(joining) ? "the public rooms" : "'" + joining + "'", 180f));
            Joining = false;
            joinTurn++;
            if (runner == null || !runner.IsRunning)
            {
                RetryLater(Kind, joining ?? "");
            }
        }
        if (quitting || Joining)
        {
            strandedSince = -1f;
            return;
        }
        if (GillaModeration.Kicked)
        {
            wasIn = false;
            rejoining = false;
            strandedSince = -1f;
            return;
        }
        if (runner != null && runner.IsRunning)
        {
            wasIn = true;
            rejoining = false;
            strandedSince = -1f;
            // RECOVERY: unsure — the build notes where to go back to inside the join; here, while in the room.
            rejoinKind = Kind;
            rejoinCode = RoomCode;
            rejoinPublic = IsPublicRoom;
            return;
        }
        if (wasIn)
        {
            wasIn = false;
            // RECOVERY: unsure — the build asks a check here (a ban, by its use) that ends in the "BANNED" label.
            if (GillaCloud.Banned)
            {
                RoomLabel = "BANNED";
                return;
            }
            rejoinAt = now + FirstRejoin();
            Debug.LogWarning("[Network] out of the room (" + RoomLabel + ") without leaving it: back into " + string.Format("{0} in {1:0.0} s", rejoinCode.Length > 0 ? rejoinCode : "the public rooms", rejoinAt - now));
            RoomLabel = "OFFLINE";
            joinWhy = "";
            rejoining = true;
            rejoinWait = 2f;
            if (voice != null && mic != null)
            {
                mic.Restart();
            }
            return;
        }
        if (rejoining)
        {
            strandedSince = -1f;
            if (now < rejoinAt) return;
            if (GillaCloud.Banned)
            {
                rejoining = false;
                return;
            }
            rejoinWait = Mathf.Min(rejoinWait + rejoinWait, MostRejoinWait);
            rejoinAt = now + GillaBackoff.Spread(rejoinWait, 0.25f);
            Debug.Log(string.Format("[Network] back into the dropped room ({0}): tried again {1:0} s on if it doesn't take", rejoinCode.Length > 0 ? rejoinCode : "the public rooms", rejoinAt - now));
            if (rejoinCode.Length > 0)
            {
                // RECOVERY: kept for project callers (not in build): a public room is looked for as public.
                nextVisible = rejoinPublic;
                nextMustExist = rejoinPublic;
            }
            Join(rejoinKind, rejoinCode, Look.Before);
            return;
        }
        if (RoomLabel == "NOT CONNECTED" || GillaCloud.Banned)
        {
            strandedSince = -1f;
            return;
        }
        if (strandedSince < 0f)
        {
            strandedSince = now;
            return;
        }
        if (now - strandedSince < 15f) return;
        strandedSince = -1f;
        Debug.LogWarning("[Network] in no room, and nothing was trying to get you into one (" + RoomLabel + "): trying " + (string.IsNullOrEmpty(joining) ? "the public rooms" : "'" + joining + "'") + " again");
        RetryLater(Kind, joining ?? "");
    }

    // A join didn't work: tried again in a moment (WatchForDrop goes on waiting longer each time).
    private void RetryLater(Lobby kind, string code)
    {
        if (code == null) code = "";
        rejoinKind = kind;
        rejoinCode = code;
        rejoining = true;
        rejoinWait = 2f;
        rejoinAt = Time.unscaledTime + FirstRejoin();
        Debug.Log(string.Format("[Network] trying {0} again in {1:0.0} s", code.Length > 0 ? "'" + code + "'" : "the public rooms", rejoinAt - Time.unscaledTime));
    }

    // Trying to get back into a dropped room (and not in one).
    public bool Rejoining { get { return rejoining && (runner == null || !runner.IsRunning); } }

    // Whether the rejoin goes back to the same room (by its code), not just any public room.
    public bool RejoinsByCode { get { return rejoinCode.Length > 0; } }

    // Not back into the dropped room by itself: a public room instead.
    public void RejoinPublicInstead()
    {
        if (string.IsNullOrEmpty(rejoinCode)) return;
        Debug.LogWarning("[Network] not going back into '" + rejoinCode + "' by itself: the public rooms instead");
        rejoinCode = "";
    }

    // Away from the headset for long (GillaIdle): out of the room, so it has a place for someone else.
    public void LeaveIdle()
    {
        Disconnect("AWAY: MOVE TO REJOIN");
    }

    // Back from being away: the room you were in.
    public void BackFromIdle()
    {
        Ask(rejoinKind, rejoinCode, false);
    }
}
