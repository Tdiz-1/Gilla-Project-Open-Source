// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (round 3), the party part: a public room held for your party on its
// way in. HoldForParty keeps a room you're the master of out of the public list till your party's all here
// (or its 45 s wait runs out); AskPlaces has your ape ask the room's master to hold places for the party still
// coming in (NetworkApe.AskPlaces), and lets go of them when the party's here or its 45 s run out.
//  - RECOVERY: kept for project callers (not in build): PartyScout, PartyJoin, FollowParty, PartyJoined,
//    PartyJoinFailed, Back and PartyTick below are the project's; the build takes the party along through a
//    GillaGroupJoin the project doesn't have.
//
// A party's leader at the computer takes the party along (GillaParty has the party and its messages):
//  - nothing typed (a public room): GillaOnline looks through the lobby's public rooms for one with places
//    for everyone; there's none (or the list can't be had), a new public room. The members by the
//    computer are sent its code (GillaParty.Go) and everyone joins it.
//  - a code (a private room): the leader goes first and looks; the members wait (GillaParty.StandBy). It
//    has places for them all: the leader's word sends them (GillaParty.Word). It hasn't: "LOBBY TOO BIG
//    FOR SERVER" and the leader comes back. It's full: "SERVER FULL" and the leader comes back.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;

public partial class NetworkBootstrap
{
    private sealed class PartyScout
    {
        public Lobby kind;
        public string code;
        public int coming;
        public string backCode;
        public bool backPublic;
        public Lobby backKind;
        public float at;
    }

    private PartyScout scout;
    private string partyMoving;
    private bool partyFollowing;
    private bool partyFinding;
    // How long a party's room is held for it (HoldForParty, AskPlaces).
    private const float PartyWait = 45f;
    // The room kept out of the public list till your party's in it, till when, and when it was last looked at.
    private string partyHoldRoom = "";
    private float partyHoldUntil;
    private float partyHoldAt;
    // The room your ape asks to hold places in for your party, till when, and when it was last looked at.
    private string partyPlacesRoom = "";
    private float partyPlacesUntil;
    private float partyPlacesAt;

    // In the room held for your party on its way in.
    public bool HeldForParty
    {
        get
        {
            if (string.IsNullOrEmpty(partyHoldRoom) || runner == null || !runner.IsRunning) return false;
            SessionInfo s = runner.SessionInfo;
            return s != null && s.Name == partyHoldRoom;
        }
    }

    // Whether the hold on a room for your party is done: its time's up, you aren't leading, or they're all here.
    public static bool PartyHoldDone(float now, float until, bool leading, bool allHere)
    {
        return now >= until || !leading || allHere;
    }

    // RECOVERY: unsure — the build starts these holds inside its join (GillaGroupJoin); here the party's move
    // to a public room starts them (PartyJoined).
    private void HoldRoomForParty(string room)
    {
        if (string.IsNullOrEmpty(room)) return;
        float now = Time.unscaledTime;
        partyHoldRoom = room;
        partyHoldUntil = now + PartyWait;
        partyPlacesRoom = room;
        partyPlacesUntil = now + PartyWait;
    }

    // The build asks GillaParty.AllHere and GillaParty.StillComing (stand-ins switched to the rebuilt GillaParty).
    private static bool PartyAllHere { get { return GillaParty.AllHere; } }

    private static int PartyStillComing { get { return GillaParty.StillComing; } }

    // Every 0.5 s: the room kept out of the public list for your party is shown again once the hold's done.
    private void HoldForParty()
    {
        if (string.IsNullOrEmpty(partyHoldRoom)) return;
        float now = Time.unscaledTime;
        if (now < partyHoldAt) return;
        partyHoldAt = now + 0.5f;
        if (runner == null || !runner.IsRunning || Joining) return;
        SessionInfo s = runner.SessionInfo;
        if (s == null || !s.IsValid) return;
        string room = partyHoldRoom;
        if ((s.Name ?? "") != room)
        {
            partyHoldRoom = "";
            return;
        }
        bool leading = GillaParty.Leading;
        bool allHere = leading && PartyAllHere;
        if (!PartyHoldDone(now, partyHoldUntil, leading, allHere)) return;
        partyHoldRoom = "";
        if (room == closedForGood) return;
        if (!runner.IsSharedModeMasterClient) return;
        s.IsVisible = true;
        string why = allHere ? "your party's all here" : (!leading ? "no party to wait for" : (now >= partyHoldUntil ? string.Format("your party's {0:0} s wait ran out", PartyWait) : ""));
        Debug.Log("[Network] '" + room + "' is in the public rooms now (" + why + ")");
    }

    // Every second: your ape asks the room's master to hold places for the party still coming in; once it's
    // here (or its time's up) the places are let go of.
    private void AskPlaces()
    {
        if (string.IsNullOrEmpty(partyPlacesRoom)) return;
        float now = Time.unscaledTime;
        if (now < partyPlacesAt) return;
        partyPlacesAt = now + 1f;
        if (Joining) return;
        if (RoomName != partyPlacesRoom)
        {
            partyPlacesRoom = "";
            return;
        }
        NetworkApe ape = NetworkApe.Local;
        if (ape == null || ape.Object == null || !ape.Object.HasStateAuthority) return;
        int coming = PartyStillComing;
        if (coming > 0)
        {
            bool waiting = now < partyPlacesUntil;
            ape.AskPlaces(waiting ? coming : 0);
            if (waiting) return;
        }
        else
        {
            ape.AskPlaces(0);
        }
        string why = GillaParty.Leading ? (coming >= 1 ? string.Format("your party's {0:0} s ran out", PartyWait) : "your party's all here") : "no party to hold places for";
        Debug.Log("[Network] '" + partyPlacesRoom + "': " + why + ": its places let go of");
        partyPlacesRoom = "";
    }

    // The leader's typed join, with the party: true when this took it over.
    private bool PartyJoin(Lobby kind, string code)
    {
        if (!GillaParty.Leading) return false;
        if (partyFinding)
        {
            GillaParty.Tell("FINDING A ROOM FOR YOUR PARTY: WAIT");
            return true;
        }
        List<NetworkApe> coming = GillaParty.NearComputer();
        if (coming.Count == 0) return false;
        int need = coming.Count + 1;
        if (need > RoomPlaces)
        {
            GillaParty.Tell("LOBBY TOO BIG FOR SERVER");
            return true;
        }
        if (code.Length == 0)
        {
            GillaOnline online = GetComponent<GillaOnline>();
            if (online == null)
            {
                return false;
            }
            partyFinding = true;
            GillaParty.Tell("FINDING A ROOM FOR YOUR PARTY OF " + need);
            string region = runner != null && runner.IsRunning && runner.SessionInfo != null && runner.SessionInfo.IsValid ? runner.SessionInfo.Region : null;
            online.FindRoomFor(LobbyName(kind), Prefix, need, region, (found, why) =>
            {
                partyFinding = false;
                if (this == null) return;
                string target = string.IsNullOrEmpty(found) ? NewPublicCode() : found;
                GillaParty.LeadIn(Time.unscaledTime, Prefix + target, true, RoomPlaces, 0, 0, true);
                Debug.Log("[Network] the party of " + need + " goes to " + (string.IsNullOrEmpty(found) ? "a new public room " : "the public room ") + target + (string.IsNullOrEmpty(why) ? "" : " (" + why + ")"));
                GillaParty.Go(coming.Where(a => a != null).ToList(), kind, target, true);
                partyMoving = target;
                nextVisible = true;
                Join(kind, target, Look.Typed);
            });
            return true;
        }
        scout = new PartyScout
        {
            kind = kind,
            code = code,
            coming = coming.Count,
            backCode = runner != null && runner.IsRunning ? RoomCode : "",
            backPublic = IsPublicRoom,
            backKind = Kind,
            at = Time.unscaledTime
        };
        probeBack = scout.backCode;
        GillaParty.StandBy(coming, kind, code);
        Join(kind, code, Look.Typed);
        return true;
    }

    // A member: to where the leader said.
    public void FollowParty(Lobby kind, string code, bool visible)
    {
        if (string.IsNullOrEmpty(code)) return;
        partyFollowing = true;
        JoinSession(kind, code, visible, false);
    }

    // Joined: if it was the leader's look for the party, are there places for them all?
    private void PartyJoined(Lobby kind, string code, bool visible, string cameFrom, bool cameFromPublic, Lobby cameFromKind)
    {
        partyFollowing = false;
        if (partyMoving != null && partyMoving == code)
        {
            partyMoving = null;
            HoldRoomForParty(RoomName);
        }
        PartyScout s = scout;
        if (s == null || s.code != code) return;
        scout = null;
        SessionInfo info = runner.SessionInfo;
        int places = PlacesIn(info);
        int taken = Taken(runner.ActivePlayers.Count(), info.PlayerCount);
        GillaParty.RoomForParty fit = GillaParty.LeadIn(Time.unscaledTime, info.Name, info.IsVisible, places, taken, s.coming, info.IsOpen);
        if (fit == GillaParty.RoomForParty.Fits)
        {
            GillaParty.Word(null, code, kind, info.IsVisible);
            GillaParty.Tell("YOUR PARTY IS COMING");
            return;
        }
        GillaParty.Word("LOBBY TOO BIG FOR SERVER", null, kind, false);
        Debug.Log(string.Format("[Network] '{0}' has {1} of {2} places taken: no room for a party of {3}, back", info.Name, taken, places, s.coming + 1));
        Back(s);
    }

    // A join failed: the leader's look, or the party's move, or a member following.
    private bool PartyJoinFailed(Lobby kind, string code, ShutdownReason reason, string cameFrom, bool cameFromPublic, Lobby cameFromKind)
    {
        string said = reason == ShutdownReason.GameIsFull || reason == ShutdownReason.MaxCcuReached ? "SERVER FULL" : "COULDN'T GET IN: " + JoinWhy(reason, "");
        if (scout != null && scout.code == code)
        {
            PartyScout s = scout;
            scout = null;
            GillaParty.Word(said, null, kind, false);
            Back(s);
            return true;
        }
        if (partyMoving != null && partyMoving == code)
        {
            partyMoving = null;
            GillaParty.Tell(said);
            Join(kind, "", Look.None);
            return true;
        }
        if (partyFollowing)
        {
            partyFollowing = false;
            GillaParty.Tell(reason == ShutdownReason.GameIsFull ? "SERVER FULL" : "COULDN'T FOLLOW YOUR LEADER");
        }
        return false;
    }

    // The leader back where the party is.
    private void Back(PartyScout s)
    {
        if (s.backCode.Length > 0)
        {
            nextVisible = s.backPublic;
            nextMustExist = s.backPublic;
        }
        Join(s.backKind, s.backCode, Look.Before);
    }

    private void PartyTick()
    {
        // RECOVERY: unsure — the build's Update calls these itself; here they ride along with PartyTick.
        HoldForParty();
        AskPlaces();
        if (scout != null && Time.unscaledTime - scout.at > 90f && !Joining)
        {
            scout = null;
        }
    }
}
