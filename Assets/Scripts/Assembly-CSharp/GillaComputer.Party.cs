// The computer's PARTY page (GillaParty): your party, an invite to you, and the players near you to
// invite. 1-5 invites a player near you; OPTION 1 leaves the party; OPTION 2 / OPTION 3 say yes / no to
// the newest invite; LEFT / RIGHT pick a member and ENTER takes them out (the leader). As the leader, a
// room joined here (CODE page) takes the members by the computer along.
// (Wired into GillaComputer's pages by: "PARTY" in PageNames, page == PartyPage -> PartyKey / DrawParty,
// and PartyState() in Redraw's state.)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public partial class GillaComputer
{
    public const int PartyPage = 3;
    private const float InviteReach = 8f;
    private const int MostNear = 5;
    private static int partyPick;

    // Players in your room near you, nearest first: who the digits invite.
    private static List<NetworkApe> PartyNear()
    {
        NetworkApe me = NetworkApe.Local;
        Vector3 at = me != null && me.head != null ? me.head.position : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
        return NetworkApe.All
            .Where(a => a != null && !a.IsLocal && !string.IsNullOrEmpty(a.AccountId) && a.head != null && (a.head.position - at).sqrMagnitude <= InviteReach * InviteReach)
            .Where(a => !GillaParty.IsMember(a.AccountId))
            .OrderBy(a => (a.head.position - at).sqrMagnitude)
            .Take(MostNear)
            .ToList();
    }

    private static List<GillaParty.Member> PartyOthers()
    {
        GillaParty.State s = GillaParty.Now;
        if (s.members == null) return new List<GillaParty.Member>();
        return s.members.Where(m => m != null && m.id != GillaParty.You).ToList();
    }

    private static void PartyKey(string id, bool digit)
    {
        GillaParty.Watched();
        if (digit)
        {
            int n = id[0] - '1';
            List<NetworkApe> near = PartyNear();
            if (n >= 0 && n < near.Count)
            {
                GillaParty.Invite(near[n].AccountId, near[n].PlayerName);
            }
            return;
        }
        List<GillaParty.Ask> asks = GillaParty.Now.asks;
        GillaParty.Ask newest = asks != null && asks.Count > 0 ? asks[asks.Count - 1] : null;
        List<GillaParty.Member> others = PartyOthers();
        switch (id)
        {
            case "OPTION 1":
                GillaParty.Leave();
                break;
            case "OPTION 2":
                if (newest != null) GillaParty.Answer(newest.id, newest.name, true);
                break;
            case "OPTION 3":
                if (newest != null) GillaParty.Answer(newest.id, newest.name, false);
                break;
            case "LEFT":
                if (others.Count > 0) partyPick = (partyPick + others.Count - 1) % others.Count;
                break;
            case "RIGHT":
                if (others.Count > 0) partyPick = (partyPick + 1) % others.Count;
                break;
            case "ENTER":
                if (GillaParty.Leading && others.Count > 0)
                {
                    GillaParty.Member m = others[Mathf.Clamp(partyPick, 0, others.Count - 1)];
                    GillaParty.Kick(m.id, m.name);
                }
                break;
        }
    }

    // What the page shows, for Redraw's state (a change redraws it).
    private static string PartyState()
    {
        if (page != PartyPage) return "";
        bool saying = Time.unscaledTime - GillaParty.SaidAt < 6f;
        return GillaParty.Version + "|" + partyPick + "|" + string.Join(",", PartyNear().Select(a => a.AccountId).ToArray()) + "|" + (saying ? GillaParty.Said : "");
    }

    private static string Short(string name, int most)
    {
        if (string.IsNullOrEmpty(name)) return "?";
        name = name.ToUpperInvariant();
        return name.Length > most ? name.Substring(0, most) : name;
    }

    private void DrawParty(ScreenFont.Style hint)
    {
        GillaParty.Watched();
        ScreenFont.Style sel = new ScreenFont.Style { bold = true, scale = 1, slant = 0f, colours = Milk };
        ScreenFont.Style dim = new ScreenFont.Style { bold = false, scale = 1, slant = 0f, colours = Dim };
        ScreenFont.Style label = new ScreenFont.Style { scale = 1, slant = 0f, colours = Orange };
        Line(text, 198, 40, "PARTY", new ScreenFont.Style { scale = 2, slant = 0f, colours = Heading, along = true }, true);
        GillaParty.State s = GillaParty.Now;
        int y = 58;
        List<GillaParty.Ask> asks = s.asks ?? new List<GillaParty.Ask>();
        if (asks.Count > 0)
        {
            GillaParty.Ask newest = asks[asks.Count - 1];
            Line(text, 86, y, Short(newest.name, 14) + " ASKS YOU TO THEIR PARTY", label, false);
            y += 11;
        }
        List<GillaParty.Member> others = PartyOthers();
        if (GillaParty.InParty)
        {
            Line(text, 86, y, (GillaParty.Leading ? "YOU LEAD (" : "LEADER " + Short(GillaParty.LeaderName, 12) + " (") + s.members.Count + "/" + GillaParty.MostMembers + ")", sel, false);
            y += 11;
            partyPick = others.Count > 0 ? Mathf.Clamp(partyPick, 0, others.Count - 1) : 0;
            for (int i = 0; i < others.Count && i < GillaParty.MostMembers; i++)
            {
                int col = i % 2;
                int row = i / 2;
                bool picked = GillaParty.Leading && i == partyPick;
                if (picked) Line(text, 86 + col * 112, y + row * 10, ">", sel, false);
                Line(text, 94 + col * 112, y + row * 10, Short(others[i].name, 13) + (others[i].lead ? "*" : ""), picked ? sel : dim, false);
            }
            y += ((Mathf.Min(others.Count, GillaParty.MostMembers) + 1) / 2) * 10 + 3;
        }
        else
        {
            Line(text, 86, y, "NO PARTY: INVITE SOMEONE NEAR YOU", dim, false);
            y += 13;
        }
        List<NetworkApe> near = PartyNear();
        if (!GillaParty.InParty || GillaParty.Leading)
        {
            if (near.Count == 0)
            {
                Line(text, 86, y, "NOBODY NEAR YOU TO INVITE", dim, false);
            }
            else
            {
                for (int i = 0; i < near.Count; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    bool asked = GillaParty.IsInvited(near[i].AccountId);
                    Line(text, 86 + col * 112, y + row * 10, (i + 1) + " " + Short(near[i].PlayerName, 12) + (asked ? " ..." : ""), asked ? dim : sel, false);
                }
            }
        }
        if (Time.unscaledTime - GillaParty.SaidAt < 6f && !string.IsNullOrEmpty(GillaParty.Said))
        {
            Line(text, 198, 140, Short(GillaParty.Said, 38), label, true);
        }
        Line(text, 160, 172, "1-5 invite, OPTION 1 leave the party", hint, true);
        Line(text, 160, 181, "OPTION 2 / 3: yes / no to an invite", hint, true);
        Line(text, 160, 190, GillaParty.Leading ? "LEFT/RIGHT pick, ENTER take out" : "The leader's joins take you along", hint, true);
    }
}
