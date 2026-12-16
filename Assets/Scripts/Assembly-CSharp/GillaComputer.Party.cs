// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The computer's PARTY page, as the newer build lays it out (its PartyLine, PartyLines, partyRow, partyTop,
// PartyShowsGroup, FriendsKey, GroupKey, DrawFriends, DrawGroup, PartyStatus): parties are made from your
// FRIENDS (the people you've added in game: GillaFriends), never from whoever's standing near you.
//  - Friends (the page as it opens): every friend, A-Z, ONLINE or OFFLINE (or IN PARTY / ASKED), four at
//    a time with ^ / v when there are more. ENTER picks the next, [<] the one before; OPTION 1 asks the
//    picked friend into your party (GillaParty.Invite: one in your room is asked there and then; one online
//    elsewhere sees it through your presence within about a minute, from a public room). 0 shows the group.
//  - Group (0 again: back to your friends): your party's members (LEADER, MEMBER, YOU) and who's been asked.
//    OPTION 1 leaves the party; the leader takes the picked member out with [<].
//  - On both: an invite to you shows on the status line; OPTION 2 / OPTION 3 say yes / no to it (yes to a
//    friend in another room takes you to their room first: GillaParty).
// (Wired into GillaComputer's pages by: "PARTY" in PageNames, page == PartyPage -> PartyKey / DrawParty,
// and PartyState() in Redraw's state.)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public partial class GillaComputer
{
    public const int PartyPage = 3;
    private const int PartyShown = 4;
    private const int PartyFirstY = 72;
    private const int PartyGap = 14;
    private static int partyRow;
    private static int partyTop;
    private static string partyPickId;
    private static bool partyGroup;

    // One line of the PARTY page's list. kind: 0 a friend, 1 a member of your party, 2 asked into it.
    public struct PartyLine
    {
        public int kind;
        public string id;
        public string name;
        public string value;
        public bool dim;
    }

    // The picked line, and whether the page shows your group (else your friends).
    public int PartyRowAt { get { return partyRow; } }

    public bool PartyShowsGroup { get { return partyGroup; } }

    public static List<PartyLine> PartyLines()
    {
        List<PartyLine> lines = new List<PartyLine>();
        if (partyGroup)
        {
            GillaParty.State s = GillaParty.Now;
            if (s.members != null)
            {
                foreach (GillaParty.Member m in s.members)
                {
                    if (m == null || string.IsNullOrEmpty(m.id)) continue;
                    bool me = m.id == GillaParty.You;
                    lines.Add(new PartyLine { kind = 1, id = m.id, name = string.IsNullOrEmpty(m.name) ? "?" : m.name, value = m.lead ? "LEADER" : (me ? "YOU" : "MEMBER"), dim = false });
                }
            }
            if (s.invited != null)
            {
                foreach (GillaParty.Ask a in s.invited)
                {
                    if (a == null || string.IsNullOrEmpty(a.id)) continue;
                    lines.Add(new PartyLine { kind = 2, id = a.id, name = string.IsNullOrEmpty(a.name) ? "?" : a.name, value = "ASKED", dim = true });
                }
            }
            return lines;
        }
        List<GillaFriends.Friend> friends = GillaFriends.Now.friends;
        if (friends == null) return lines;
        foreach (GillaFriends.Friend f in friends.Where(x => x != null && !string.IsNullOrEmpty(x.id)).OrderBy(x => x.name ?? "", StringComparer.OrdinalIgnoreCase))
        {
            bool here = InYourRoom(f.id);
            bool on = f.on || here;
            string value;
            if (GillaParty.IsMember(f.id)) value = "IN PARTY";
            else if (GillaParty.IsInvited(f.id)) value = "ASKED";
            else value = on ? "ONLINE" : "OFFLINE";
            lines.Add(new PartyLine { kind = 0, id = f.id, name = string.IsNullOrEmpty(f.name) ? "?" : f.name, value = value, dim = !on });
        }
        return lines;
    }

    private static bool InYourRoom(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        foreach (NetworkApe a in NetworkApe.All)
        {
            if (a != null && !a.IsLocal && a.AccountId == id) return true;
        }
        return false;
    }

    // The newest invite to you (null: none).
    private static GillaParty.Ask NewestAsk()
    {
        List<GillaParty.Ask> asks = GillaParty.Now.asks;
        return asks != null && asks.Count > 0 ? asks[asks.Count - 1] : null;
    }

    // Keeps the pick on the same person while the list changes under it, and the pick in sight.
    private static void KeepPick(List<PartyLine> lines)
    {
        if (lines.Count == 0)
        {
            partyRow = 0;
            partyTop = 0;
            partyPickId = null;
            return;
        }
        int at = partyPickId != null ? lines.FindIndex(l => l.id == partyPickId) : -1;
        partyRow = at >= 0 ? at : Mathf.Clamp(partyRow, 0, lines.Count - 1);
        partyPickId = lines[partyRow].id;
        if (partyRow < partyTop) partyTop = partyRow;
        if (partyRow >= partyTop + PartyShown) partyTop = partyRow - PartyShown + 1;
        partyTop = Mathf.Clamp(partyTop, 0, Mathf.Max(0, lines.Count - PartyShown));
    }

    private static void OpenParty()
    {
        GillaParty.Watched();
        GillaFriends.Watched();
    }

    private static void PartyKey(string id, bool digit)
    {
        OpenParty();
        GillaParty.Ask newest = NewestAsk();
        if (id == "OPTION 2" || id == "OPTION 3")
        {
            if (newest != null) GillaParty.Answer(newest.id, newest.name, id == "OPTION 2");
            return;
        }
        if (id == "0")
        {
            partyGroup = !partyGroup;
            partyRow = 0;
            partyTop = 0;
            partyPickId = null;
            return;
        }
        List<PartyLine> lines = PartyLines();
        KeepPick(lines);
        if (partyGroup) GroupKey(id, lines);
        else FriendsKey(id, lines);
        KeepPick(lines);
    }

    private static void Pick(List<PartyLine> lines, int by)
    {
        if (lines.Count == 0) return;
        partyRow = ((partyRow + by) % lines.Count + lines.Count) % lines.Count;
        partyPickId = lines[partyRow].id;
    }

    private static void FriendsKey(string id, List<PartyLine> lines)
    {
        switch (id)
        {
            case "ENTER": Pick(lines, 1); break;
            case "BACK": Pick(lines, -1); break;
            case "OPTION 1":
                if (lines.Count > 0)
                {
                    PartyLine l = lines[partyRow];
                    GillaParty.Invite(l.id, l.name);
                }
                break;
        }
    }

    private static void GroupKey(string id, List<PartyLine> lines)
    {
        switch (id)
        {
            case "ENTER": Pick(lines, 1); break;
            case "OPTION 1": GillaParty.Leave(); break;
            case "BACK":
                if (GillaParty.Leading && lines.Count > 0)
                {
                    PartyLine l = lines[partyRow];
                    if (l.kind == 1 && l.id != GillaParty.You) GillaParty.Kick(l.id, l.name);
                }
                break;
        }
    }

    // The line under the title: an invite to you, else where you stand.
    private static string PartyStatus()
    {
        GillaParty.Ask newest = NewestAsk();
        if (newest != null) return Short(newest.name, 14) + " ASKS YOU IN";
        if (!GillaParty.InParty) return "NOT IN A PARTY";
        int n = GillaParty.Now.members != null ? GillaParty.Now.members.Count : 0;
        return (GillaParty.Leading ? "YOU LEAD: " : "IN A PARTY: ") + n + "/" + GillaParty.MostMembers;
    }

    private static string PartySaid()
    {
        float t = Time.unscaledTime;
        bool party = t - GillaParty.SaidAt < 6f && !string.IsNullOrEmpty(GillaParty.Said);
        bool friends = t - GillaFriends.SaidAt < 6f && !string.IsNullOrEmpty(GillaFriends.Said);
        if (party && (!friends || GillaParty.SaidAt >= GillaFriends.SaidAt)) return GillaParty.Said;
        return friends ? GillaFriends.Said : "";
    }

    // What the page shows, for Redraw's state (a change redraws it).
    private static string PartyState()
    {
        if (page != PartyPage) return "";
        List<PartyLine> lines = PartyLines();
        KeepPick(lines);
        StringBuilder b = new StringBuilder();
        b.Append(partyGroup ? "G" : "F").Append(partyRow).Append(',').Append(partyTop).Append('|').Append(GillaParty.Version).Append('|');
        b.Append(GillaFriends.Heard ? 'h' : '-').Append('|').Append(PartyStatus()).Append('|').Append(PartySaid()).Append('|');
        foreach (PartyLine l in lines) b.Append(l.id).Append(l.value).Append(';');
        return b.ToString();
    }

    private static string Short(string name, int most)
    {
        if (string.IsNullOrEmpty(name)) return "?";
        name = name.ToUpperInvariant();
        return name.Length > most ? name.Substring(0, most) : name;
    }

    private void DrawParty(ScreenFont.Style hint)
    {
        OpenParty();
        Line(text, 198, 40, "PARTY", new ScreenFont.Style { scale = 2, slant = 0f, colours = Heading, along = true }, true);
        string corner = partyGroup ? "0: FRIENDS" : "0: GROUP";
        Line(text, 306 - Measure(corner), 40, corner, new ScreenFont.Style { scale = 1, slant = 0f, colours = Milk }, false);
        bool asked = NewestAsk() != null;
        Line(text, 198, 57, PartyStatus(), new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = asked ? Orange : Lime }, true);
        List<PartyLine> lines = PartyLines();
        KeepPick(lines);
        if (partyGroup) DrawGroup(lines, hint, asked);
        else DrawFriends(lines, hint, asked);
        string said = PartySaid();
        if (said.Length > 0) Line(text, 198, 130, Fit(said.ToUpperInvariant(), 226), new ScreenFont.Style { scale = 1, slant = 0f, colours = Orange }, true);
    }

    private void DrawFriends(List<PartyLine> lines, ScreenFont.Style hint, bool asked)
    {
        ScreenFont.Style dim = new ScreenFont.Style { scale = 1, slant = 0f, colours = Dim };
        if (lines.Count == 0)
        {
            Line(text, 198, 86, GillaFriends.Heard ? "NO FRIENDS YET" : "LOOKING FOR YOUR FRIENDS...", dim, true);
            if (GillaFriends.Heard) Line(text, 198, 98, "ADD FRIENDS IN GAME TO PARTY UP", dim, true);
        }
        else
        {
            DrawLines(lines);
        }
        Line(text, 160, 172, asked ? "OPTION 2] Yes   OPTION 3] No" : "OPTION 1] Ask them into your party", hint, true);
        Line(text, 160, 181, "ENTER: next", hint, true);
    }

    private void DrawGroup(List<PartyLine> lines, ScreenFont.Style hint, bool asked)
    {
        ScreenFont.Style dim = new ScreenFont.Style { scale = 1, slant = 0f, colours = Dim };
        if (lines.Count == 0)
        {
            Line(text, 198, 86, "NOBODY IN YOUR PARTY YET", dim, true);
            Line(text, 198, 98, "0: PICK FRIENDS TO ASK", dim, true);
        }
        else
        {
            DrawLines(lines);
        }
        if (asked) Line(text, 160, 172, "OPTION 2] Yes   OPTION 3] No", hint, true);
        else Line(text, 160, 172, GillaParty.InParty ? "OPTION 1] Leave the party" : "0: back to your friends", hint, true);
        Line(text, 160, 181, GillaParty.Leading ? "ENTER: next   [<] Take them out" : "ENTER: next", hint, true);
    }

    // The list, PartyShown lines from partyTop: the picked one over the bar, the value on the right, and
    // ^ / v when there's more above / below.
    private void DrawLines(List<PartyLine> lines)
    {
        int end = Mathf.Min(lines.Count, partyTop + PartyShown);
        ScreenFont.Style mark = new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = Milk };
        for (int i = partyTop; i < end; i++)
        {
            PartyLine l = lines[i];
            int y = PartyFirstY + (i - partyTop) * PartyGap;
            bool picked = i == partyRow;
            if (picked)
            {
                Fill(84, y - 2, 228, 11, Bar);
                Line(text, 87, y, ">", mark, false);
            }
            Color32[] valueColours = l.value == "ONLINE" || l.value == "LEADER" ? Lime : (l.value == "OFFLINE" || l.dim ? Dim : (l.value == "YOU" || l.value == "MEMBER" ? Milk : Orange));
            int w = Measure(l.value);
            Line(text, ValueRight - w, y, l.value, new ScreenFont.Style { bold = picked, scale = 1, slant = 0f, colours = valueColours }, false);
            Line(text, 96, y, Fit(l.name, ValueRight - w - 12 - 96), new ScreenFont.Style { bold = picked, scale = 1, slant = 0f, colours = picked ? Milk : (l.dim ? Grey : Milk) }, false);
            if (i == partyTop && partyTop > 0) Line(text, 300, y, "^", mark, false);
            if (i == end - 1 && end < lines.Count) Line(text, 300, y, "v", mark, false);
        }
    }
}
