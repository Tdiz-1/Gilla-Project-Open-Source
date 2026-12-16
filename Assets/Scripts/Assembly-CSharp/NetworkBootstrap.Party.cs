// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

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
        if (scout != null && Time.unscaledTime - scout.at > 90f && !Joining)
        {
            scout = null;
        }
    }
}
