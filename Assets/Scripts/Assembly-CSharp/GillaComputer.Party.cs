// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source): rebuilt method by method
// from the build's code. GillaComputer's PARTY page, two views (0 switches):
//  - Friends: who asks you in, your party, who you asked, then your friends (GillaFriends), online first,
//    A-Z; four at a time with ^ / v. ENTER / RIGHT pick the next, LEFT the one before; OPTION 1 invites
//    (or says yes), OPTION 2 kicks / cancels (or says no), OPTION 3 twice leaves (or ends) the party.
//  - Group: a lobby to go to with whoever stands at this computer (GillaGroupJoin). LEFT / RIGHT or 1-5
//    pick it, ENTER goes.
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class GillaComputer
{
    public struct PartyLine
    {
        public int kind;   // 0 asks you, 1 in your party, 2 asked by you, 3 a friend
        public string id;
        public string name;
        public string value;
        public bool dim;
    }

    public static readonly NetworkBootstrap.Lobby[] PartyModes = new[]
    {
        NetworkBootstrap.Lobby.Splash, NetworkBootstrap.Lobby.Regular, NetworkBootstrap.Lobby.Monster,
        NetworkBootstrap.Lobby.Sandbox, NetworkBootstrap.Lobby.Pvp
    };
    private static int partyRow;
    private static int partyTop;
    private static int modeRow;
    private static bool groupView;
    private static float leaveArmedAt = -100f;

    private static readonly Comparison<GillaFriends.Friend> ByName = (x, y) =>
    {
        if (x.on != y.on) return x.on ? -1 : 1;
        return string.Compare(x.name, y.name, StringComparison.OrdinalIgnoreCase);
    };

    public static int PartyRowAt
    {
        get { return partyRow; }
    }

    public static int PartyModeAt
    {
        get { return modeRow; }
    }

    public static bool PartyShowsGroup
    {
        get { return groupView; }
    }

    public static List<PartyLine> PartyLines()
    {
        List<PartyLine> lines = new List<PartyLine>();
        GillaParty.State s = GillaParty.Now;
        string you = GillaParty.You;
        foreach (GillaParty.Ask a in s.asks)
        {
            lines.Add(new PartyLine { kind = 0, id = a.id, name = a.name, value = "ASKS YOU" });
        }
        foreach (GillaParty.Member m in s.members)
        {
            bool me = string.Equals(m.id, you, StringComparison.OrdinalIgnoreCase);
            string value = m.lead ? (me ? "YOU, LEADER" : "LEADER") : (me ? "YOU" : "IN PARTY");
            lines.Add(new PartyLine { kind = 1, id = m.id, name = m.name, value = value });
        }
        foreach (GillaParty.Ask a in s.invited)
        {
            lines.Add(new PartyLine { kind = 2, id = a.id, name = a.name, value = "ASKED", dim = true });
        }
        if (GillaParty.InParty && !GillaParty.Leading) return lines;
        List<GillaFriends.Friend> friends = new List<GillaFriends.Friend>(GillaFriends.Now.friends);
        friends.Sort(ByName);
        foreach (GillaFriends.Friend f in friends)
        {
            if (GillaParty.IsMember(f.id) || GillaParty.IsInvited(f.id)) continue;
            string value = f.on ? "ONLINE" : (f.known ? "OFFLINE" : "FRIEND");
            lines.Add(new PartyLine { kind = 3, id = f.id, name = f.name, value = value, dim = !f.on });
        }
        return lines;
    }

    // The page opens on the group view when there's no one to list.
    private static void OpenParty()
    {
        groupView = PartyLines().Count == 0;
    }

    private void PartyKey(string id, bool digit)
    {
        if (id == "0")
        {
            groupView = !groupView;
            return;
        }
        if (groupView) GroupKey(id, digit);
        else FriendsKey(id);
    }

    private static void FriendsKey(string id)
    {
        List<PartyLine> lines = PartyLines();
        int n = lines.Count;
        if (id == "ENTER" || id == "RIGHT")
        {
            if (n >= 1) partyRow = (partyRow + 1) % n;
            return;
        }
        if (id == "LEFT")
        {
            if (n >= 1) partyRow = (partyRow + n - 1) % n;
            return;
        }
        if (id == "OPTION 3")
        {
            if (!GillaParty.InParty) return;
            if (Time.unscaledTime - leaveArmedAt >= 3f)
            {
                leaveArmedAt = Time.unscaledTime;
                return;
            }
            leaveArmedAt = -100f;
            GillaParty.Leave();
            return;
        }
        if (n == 0) return;
        partyRow = Mathf.Clamp(partyRow, 0, n - 1);
        PartyLine line = lines[partyRow];
        bool me = string.Equals(line.id, GillaParty.You, StringComparison.OrdinalIgnoreCase);
        if (id == "OPTION 1")
        {
            if (line.kind == 3) GillaParty.Invite(line.id, line.name);
            else if (line.kind == 0) GillaParty.Answer(line.id, line.name, true);
        }
        else if (id == "OPTION 2")
        {
            if (line.kind == 1 || line.kind == 2)
            {
                if (!me && GillaParty.Leading) GillaParty.Kick(line.id, line.name);
            }
            else if (line.kind == 0)
            {
                GillaParty.Answer(line.id, line.name, false);
            }
        }
    }

    private void GroupKey(string id, bool digit)
    {
        int n = PartyModes.Length;
        if (id == "RIGHT") modeRow = (modeRow + 1) % n;
        else if (id == "LEFT") modeRow = (modeRow + n - 1) % n;
        else if (digit && id[0] >= '1' && id[0] < '1' + n) modeRow = id[0] - '1';
        else if (id == "ENTER") GillaGroupJoin.Start(this, PartyModes[Mathf.Clamp(modeRow, 0, n - 1)]);
    }

    private void DrawParty(ScreenFont.Style hint)
    {
        Line(text, 198, 40, "PARTY", new ScreenFont.Style { scale = 2, colours = Heading, along = true });
        Line(text, 284, 44, groupView ? "0: FRIENDS" : "0: GROUP", new ScreenFont.Style { scale = 1, colours = Grey });
        if (groupView) DrawGroup(hint);
        else DrawFriends(hint);
    }

    // The group view: who goes from this computer, and the lobbies to pick from.
    private void DrawGroup(ScreenFont.Style hint)
    {
        modeRow = Mathf.Clamp(modeRow, 0, PartyModes.Length - 1);
        bool inCode = Application.isPlaying && GillaGroupJoin.InCode;
        int going = Application.isPlaying ? GillaGroupJoin.Going(this) : 1;
        int asks = GillaParty.Now.asks.Count;
        string status;
        if (GillaGroupJoin.Saying) status = GillaGroupJoin.Said;
        else if (asks != 0) status = "NEW INVITE - PRESS 0";
        else if (inCode) status = going > 1 ? going.ToString() + " HERE WILL GO TOGETHER" : "ONLY YOU ARE AT THIS COMPUTER";
        else status = Application.isPlaying && InRoom ? "ONLY YOU GO FROM A PUBLIC LOBBY" : "JUST YOU";
        status = Fit(status, 234);
        bool loud = asks != 0 || GillaGroupJoin.Saying;
        Line(text, 198, 62, status, new ScreenFont.Style { scale = 1, bold = true, colours = loud ? Orange : Lime });

        for (int i = 0, y = 76; i < PartyModes.Length; i++, y += 18)
        {
            bool selected = i == modeRow;
            if (selected)
            {
                Fill(82, y, 234, 15, Bar);
                Line(text, 86, y + 4, ">", new ScreenFont.Style { scale = 1, bold = true, colours = Milk }, false);
            }
            // RECOVERY: the build names the lobby with an obfuscated NetworkBootstrap call (CenterArmBuffer): taken as LabelOf.
            string label = (i + 1).ToString() + "  " + NetworkBootstrap.LabelOf(PartyModes[i]);
            Line(text, 96, y + 4, label, new ScreenFont.Style { scale = 1, bold = selected, colours = selected ? Milk : Orange }, false);
        }
        ArrowsLine(160, 175, " or 1-5: pick a mode", hint);
        Line(text, 160, 185, going > 1 ? "ENTER: go there together" : "ENTER: go there", hint);
    }

    // The friends view: four lines at a time, the party's state above them, what the keys do below.
    private void DrawFriends(ScreenFont.Style hint)
    {
        List<PartyLine> lines = PartyLines();
        int n = lines.Count;
        partyRow = n >= 1 ? Mathf.Clamp(partyRow, 0, n - 1) : 0;
        if (partyRow < partyTop) partyTop = partyRow;
        if (partyRow >= partyTop + 4) partyTop = partyRow - 3;
        partyTop = Mathf.Clamp(partyTop, 0, Mathf.Max(n - 4, 0));

        float armed = Time.unscaledTime - leaveArmedAt;
        bool loud = false;
        string status;
        if (Time.unscaledTime - GillaParty.SaidAt < 4f)
        {
            bool said = !string.IsNullOrEmpty(GillaParty.Said);
            if (armed < 3f)
            {
                loud = said;
                status = GillaParty.Leading ? "OPTION 3 AGAIN ENDS YOUR PARTY" : "OPTION 3 AGAIN TO LEAVE";
            }
            else if (said)
            {
                loud = true;
                status = GillaParty.Said;
            }
            else
            {
                status = PartyStatus();
            }
        }
        else if (armed < 3f)
        {
            status = GillaParty.Leading ? "OPTION 3 AGAIN ENDS YOUR PARTY" : "OPTION 3 AGAIN TO LEAVE";
        }
        else
        {
            status = PartyStatus();
        }
        status = Fit(status, 234);
        Line(text, 198, 62, status, new ScreenFont.Style { scale = 1, bold = true, colours = armed < 3f || loud ? Orange : Lime });

        for (int i = 0, y = 76; i < 4; i++, y += 18)
        {
            if (partyTop + i >= n) break;
            PartyLine line = lines[partyTop + i];
            bool selected = partyTop + i == partyRow;
            if (selected)
            {
                Fill(82, y, 234, 15, Bar);
                Line(text, 86, y + 4, ">", new ScreenFont.Style { scale = 1, bold = true, colours = Milk }, false);
            }
            string name = Fit(string.IsNullOrEmpty(line.name) ? "..." : line.name, 150);
            Line(text, 96, y + 4, name, new ScreenFont.Style { scale = 1, bold = selected, colours = line.dim ? Dim : Orange }, false);
            Color32[] valueColours = line.kind == 0 ? Lime : (line.dim ? Dim : Milk);
            Line(text, 284, y + 4, line.value, new ScreenFont.Style { scale = 1, bold = selected, colours = valueColours });
        }
        if (n == 0)
        {
            ScreenFont.Style dim = new ScreenFont.Style { scale = 1, colours = Dim };
            Line(text, 198, 98, "NO FRIENDS YET", dim);
            Line(text, 198, 110, "ADD THEM ON THE LEADERBOARD", dim);
        }
        if (partyTop >= 1) Line(text, 312, 80, "^", new ScreenFont.Style { scale = 1, colours = Grey });
        if (partyTop + 4 < n) Line(text, 312, 134, "v", new ScreenFont.Style { scale = 1, colours = Grey });

        string keysLine = "";
        if (n >= 1)
        {
            PartyLine line = lines[partyRow];
            bool me = string.Equals(line.id, GillaParty.You, StringComparison.OrdinalIgnoreCase);
            switch (line.kind)
            {
                case 0: keysLine = "[OPTION 1] Yes   [OPTION 2] No"; break;
                case 1: keysLine = me || !GillaParty.Leading ? "" : "[OPTION 2] KICK"; break;
                case 2: keysLine = GillaParty.Leading ? "[OPTION 2] CANCEL INVITE" : ""; break;
                case 3: keysLine = "[OPTION 1] INVITE"; break;
            }
        }
        int at = 175;
        if (keysLine.Length >= 1)
        {
            Line(text, 160, 175, keysLine, hint);
            at = 185;
        }
        string leave = GillaParty.InParty ? (GillaParty.Leading ? "   [OPTION 3] End party" : "   [OPTION 3] Leave") : "";
        Line(text, 160, at, "ENTER: next" + leave, hint);
    }

    // The party's state in a line.
    private static string PartyStatus()
    {
        // As in the build: the line says so while you have no cloud sign-in and no preview. Shown only:
        // nothing here keeps anyone out (OWNER: no sign-in (kept off on purpose)).
        // RECOVERY: the build reads one of GillaCloud's own fields (the first static bool): taken as SignedIn.
        if (!GillaCloud.SignedIn && GillaParty.Preview == null) return "NOT SIGNED IN";
        GillaParty.State s = GillaParty.Now;
        if (!GillaParty.InParty)
        {
            return s.asks.Count != 0 ? "SOMEONE ASKED YOU IN" : "NOT IN A PARTY";
        }
        if (GillaParty.Leading)
        {
            return "YOUR PARTY: " + s.members.Count.ToString() + " OF " + 5.ToString();
        }
        string whose = string.IsNullOrEmpty(GillaParty.LeaderName) ? "THEIR" : GillaParty.LeaderName + "'S";
        string where;
        if (GillaParty.WithLeader) where = "WITH THEM";
        else if (s.at.on) where = string.IsNullOrEmpty(s.at.code) ? "LEADER AWAY" : "FOLLOWING";
        else where = "LEADER AWAY";
        return whose + " PARTY: " + where;
    }
}
