// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaModeRound's panel members; no method bodies survived).
// The server panel's side of the round (GillaServerPanel is the panel itself): in a private BE THE
// MONSTER room one player at a time holds the panel (PanelBy) and sets up the rounds on it:
//  - control goes by itself to the room's master client if they own the VIP bundle, else to the first
//    player (by player number: join order) who does; nobody with VIP: the panel's FREE. The holder can
//    give it up (it stays FREE, Chose GaveUp, till a VIP pokes CONTROL); a holder who leaves the room
//    passes it on to the next VIP. The owner's menu (ModMenu.Control.cs) can take it from anyone, even in
//    a public room (Chose Staff).
//  - what the holder sets: the next map (PanelMap, in place of the map vote), the mode (PanelMode, in
//    place of the mode vote; only one the room has the players for), how long the hunt is (PanelMinutes,
//    1 to 30), who the monsters are (PanelMonsters, in place of the random draw, as many as the mode has)
//    and the announcer off (PanelQuiet: no sonar pings, no hunt clock on the HUD).
//  - START THE HUNT NOW (AskStart, the shipped build's StartNow): while the room votes, the vote's cut
//    short and the hunt starts at once: the map's the panel's (else the most voted on offer, else one on
//    offer at random), the mode the panel's (else the most picked so far, else 1 MONSTER).
//  - all of it only while someone holds the panel (PanelOn): FREE, the round's the usual one. Whatever
//    was set goes when control changes hands.
// Everything's asked of the round's state authority (RPC_Panel) and checked there: the sender holds the
// panel and owns VIP (GillaServerPanel.IsVip) in a private room, or is staff (the owner's menu).
// GillaRoundCheck accepts what the panel set when it re-checks the round.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public partial class GillaModeRound
{
    // What RPC_Panel asks for.
    public const byte AskTake = 0;      // value 1: take control (it's FREE); 0: give it up
    public const byte AskMap = 1;       // value: the map (GillaMapVote's), or NoChoice: the players vote
    public const byte AskMode = 2;      // value: the mode, or NoChoice: the players pick
    public const byte AskMinutes = 3;   // value: the hunt's minutes (PanelLeastMinutes..PanelMostMinutes), 0 the usual
    public const byte AskPick = 4;      // who: value 1 one of the monsters, 0 not
    public const byte AskDraw = 5;      // the usual random draw (every pick off)
    public const byte AskQuiet = 6;     // value 1: the announcer off
    public const byte AskForce = 7;     // staff only: take control from whoever has it
    public const byte AskStart = 8;     // value 1: start the hunt now (StartNow)
    public const byte NoChoice = 255;
    // Chose: how the holder came by the panel.
    public const byte ChoseNone = 0;     // given by itself (the first VIP in the room), or nobody's had it
    public const byte ChoseGaveUp = 1;   // the holder gave it up: FREE till a VIP pokes CONTROL
    public const byte ChoseTook = 2;     // a VIP poked CONTROL while it was FREE
    public const byte ChoseStaff = 3;    // the owner's menu (anywhere, VIP or not)
    // The hunt's length on the panel's slider (minutes).
    public const int PanelLeastMinutes = 1;
    public const int PanelMostMinutes = 30;
    // How often the state authority looks for a VIP to give a FREE panel to (s).
    private const float PanelLookEvery = 1f;

    // Who holds the panel (none: FREE).
    [Networked]
    public PlayerRef PanelBy { get; set; }

    // The next map (0: the players vote; else the map + 1).
    [Networked]
    public byte PanelMap { get; set; }

    // The next mode (0: the players pick; else the mode + 1).
    [Networked]
    public byte PanelMode { get; set; }

    // The hunt's minutes (0: the usual length).
    [Networked]
    public byte PanelMinutes { get; set; }

    // The players picked as the next monsters (1: picked).
    [Networked, Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> PanelMonsters => default;

    // How the holder came by the panel (ChoseNone, ChoseGaveUp, ChoseTook, ChoseStaff).
    [Networked]
    public byte Chose { get; set; }

    // 1: the announcer's off.
    [Networked]
    public byte PanelQuiet { get; set; }

    // When the state authority next looks for a VIP to hold a FREE panel (runtime only).
    private float panelLookAt;
    // The last room name PanelRoom looked at, and whether it's one of the public ones (asked many times
    // a frame: the answer's kept while the name's the same).
    private static string publicName;
    private static bool publicWas;
    private readonly List<PlayerRef> panelGone = new List<PlayerRef>();

    // Whether runner's room is one the panel works in by itself: a private (code) BE THE MONSTER room,
    // not one of the public ones Photon matches players into.
    public static bool PanelRoom(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning)
        {
            return false;
        }
        SessionInfo info = runner.SessionInfo;
        if (info == null || !info.IsValid || info.IsVisible)
        {
            return false;
        }
        string name = info.Name;
        if (!ReferenceEquals(name, publicName))
        {
            publicName = name;
            publicWas = NetworkBootstrap.IsGamesPublicRoom(name);
        }
        if (publicWas)
        {
            return false;
        }
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.Runner == runner && boot.Kind != NetworkBootstrap.Lobby.Monster)
        {
            return false;
        }
        return true;
    }

    // How many maps the panel offers (GillaMapVote's, at most Maps).
    public static int MapsHere
    {
        get
        {
            GillaMapVote vote = GillaMapVote.Instance;
            if (vote == null || vote.maps == null) return Maps;
            return Mathf.Min(Maps, vote.maps.Length);
        }
    }

    // A hunt's usual length for this many players (s).
    public static float NormalLength(int players)
    {
        return players >= BigHunt ? BigHuntSeconds : HuntSeconds;
    }

    // Whether p's in the room now (no allocations: the panel asks every frame).
    private bool Here(PlayerRef p)
    {
        return Runner != null && !p.IsNone && Runner.IsPlayerValid(p);
    }

    // Someone holds the panel, so what they set goes.
    public bool PanelOn
    {
        get
        {
            if (!Live || !Here(PanelBy)) return false;
            return Chose == ChoseStaff || PanelRoom(Runner);
        }
    }

    // The map the panel set (-1: the players vote).
    public int PanelMapNow
    {
        get
        {
            if (!PanelOn) return -1;
            int m = PanelMap - 1;
            return m >= 0 && m < Maps ? m : -1;
        }
    }

    // The mode the panel set (-1: the players pick).
    public int PanelModeNow
    {
        get
        {
            if (!PanelOn) return -1;
            int m = PanelMode - 1;
            return m >= 0 && m < Modes ? m : -1;
        }
    }

    // The hunt's minutes the panel set (0: the usual length).
    public int PanelMinutesNow
    {
        get
        {
            if (!PanelOn || PanelMinutes == 0) return 0;
            return Mathf.Clamp(PanelMinutes, PanelLeastMinutes, PanelMostMinutes);
        }
    }

    // How many of the room the panel picked as the next monsters.
    public int PanelPicked
    {
        get
        {
            if (!PanelOn) return 0;
            return PickedHere();
        }
    }

    // The announcer's off (the panel's ANNOUNCER button): no sonar pings, no hunt clock on the HUD.
    public bool AnnouncerOff
    {
        get { return PanelOn && PanelQuiet != 0; }
    }

    // Whether the panel picked p as one of the next monsters.
    public bool PanelPicks(PlayerRef p)
    {
        if (!PanelOn) return false;
        byte v;
        return PanelMonsters.TryGet(p, out v) && v != 0;
    }

    // How many monsters may be picked: as many as the next round's mode has, leaving an ape.
    public int PanelSlots
    {
        get
        {
            int n = InRoomCount;
            return Mathf.Clamp(MonstersFor(NextMode, n), 1, Mathf.Max(1, n - 1));
        }
    }

    private int PickedHere()
    {
        int n = 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in PanelMonsters)
        {
            if (kv.Value != 0 && Here(kv.Key)) n++;
        }
        return n;
    }

    // The panel's picks among everyone, by player number, at most most of them.
    private List<PlayerRef> PanelChosen(List<PlayerRef> everyone, int most)
    {
        List<PlayerRef> chosen = new List<PlayerRef>();
        if (!PanelOn || most <= 0) return chosen;
        foreach (PlayerRef p in everyone)
        {
            if (PanelPicks(p)) chosen.Add(p);
        }
        chosen.Sort((a, b) => a.PlayerId.CompareTo(b.PlayerId));
        if (chosen.Count > most) chosen.RemoveRange(most, chosen.Count - most);
        return chosen;
    }

    // The panel's buttons, asked of the state authority, which checks them (see the top).
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Panel(byte what, byte value, PlayerRef who, RpcInfo info = default)
    {
        if (!Live) return;
        PlayerRef from = info.Source;
        if (from.IsNone) from = Runner.LocalPlayer;   // asked by the state authority itself
        if (!Here(from)) return;
        bool staff = StaffSender(from);
        bool vip = PanelRoom(Runner) && GillaServerPanel.IsVip(Runner, from);
        if (what == AskForce)
        {
            if (staff) SetHolder(from, ChoseStaff);
            return;
        }
        if (what == AskTake)
        {
            if (value == 0)
            {
                if (PanelBy == from) FreePanel(ChoseGaveUp);
                return;
            }
            if (!vip && !staff) return;
            if (Here(PanelBy) && PanelBy != from) return;   // someone else has it
            SetHolder(from, vip ? ChoseTook : ChoseStaff);
            return;
        }
        // the rest: only the holder, and only while they may hold it
        if (PanelBy != from || (!vip && !staff)) return;
        switch (what)
        {
            case AskMap:
                if (value == NoChoice) PanelMap = 0;
                else if (value < MapsHere) PanelMap = (byte)(value + 1);
                break;
            case AskMode:
                if (value == NoChoice)
                {
                    PanelMode = 0;
                }
                else if (value < Modes && ModeAllowed(value, InRoomCount))
                {
                    PanelMode = (byte)(value + 1);
                }
                TrimPicks();
                break;
            case AskMinutes:
                PanelMinutes = value == 0 ? (byte)0 : (byte)Mathf.Clamp(value, PanelLeastMinutes, PanelMostMinutes);
                break;
            case AskPick:
                if (value == 0)
                {
                    PanelMonsters.Remove(who);
                    break;
                }
                byte was;
                if (!Here(who) || (PanelMonsters.TryGet(who, out was) && was != 0)) break;
                int slots = PanelSlots;
                if (PickedHere() >= slots)
                {
                    // one monster: the new pick takes the old one's place; more: one has to go first
                    if (slots > 1) break;
                    PanelMonsters.Clear();
                }
                PanelMonsters.Set(who, 1);
                break;
            case AskDraw:
                PanelMonsters.Clear();
                break;
            case AskQuiet:
                PanelQuiet = value != 0 ? (byte)1 : (byte)0;
                break;
            case AskStart:
                if (value != 0) StartNow();
                break;
        }
    }

    // START THE HUNT NOW: while the room votes (with players enough), the rest of the vote's skipped: the map
    // (MapChosen: the panel's, else the most voted on offer, else one on offer at random) unless the mode
    // vote's already on, the mode (SettleMode: the panel's, else the most picked, else 1 MONSTER), the hunt.
    private void StartNow()
    {
        if (Phase != Vote || !Enough) return;
        if (!ModeTime)
        {
            MapChosen();
        }
        SettleMode();
        ModeTime = false;
        Begin();
    }

    // Whether whoever sent it is staff (the owner's menu): yourself on the server's admin list, anyone
    // else when their published list says owner or dev (as GillaDoor takes the owner menu's doors).
    private bool StaffSender(PlayerRef from)
    {
        if (Runner != null && from == Runner.LocalPlayer)
        {
            return GillaServerPanel.YouAreStaff;
        }
        NetworkApe ape = NetworkApe.Find(from);
        return ape != null && GillaOwned.IsStaff(ape.AccountId) == true;
    }

    // p holds the panel now (how: Chose); a new holder starts from the usual round.
    private void SetHolder(PlayerRef p, byte how)
    {
        if (PanelBy != p)
        {
            ClearPanel();
        }
        PanelBy = p;
        Chose = how;
    }

    // Nobody holds the panel (how: ChoseGaveUp stays FREE, ChoseNone goes to the next VIP).
    private void FreePanel(byte how)
    {
        ClearPanel();
        PanelBy = PlayerRef.None;
        Chose = how;
    }

    private void ClearPanel()
    {
        PanelMap = 0;
        PanelMode = 0;
        PanelMinutes = 0;
        PanelMonsters.Clear();
        PanelQuiet = 0;
    }

    // More picks than the mode has monsters (the mode changed): the highest player numbers go.
    private void TrimPicks()
    {
        int slots = PanelSlots;
        while (PickedHere() > slots)
        {
            PlayerRef last = PlayerRef.None;
            foreach (KeyValuePair<PlayerRef, byte> kv in PanelMonsters)
            {
                if (kv.Value != 0 && Here(kv.Key) && (last.IsNone || kv.Key.PlayerId > last.PlayerId)) last = kv.Key;
            }
            if (last.IsNone) break;
            PanelMonsters.Remove(last);
        }
    }

    // Each tick, on the state authority: a holder who's left (or a room the panel doesn't work in) frees
    // the panel, picks of players who've left go, and a FREE panel goes to the first VIP in the room.
    private void PanelUpkeep()
    {
        if (!PanelBy.IsNone)
        {
            if (!Here(PanelBy) || (Chose != ChoseStaff && !PanelRoom(Runner)))
            {
                FreePanel(ChoseNone);
            }
        }
        if (PanelMonsters.Count > 0)
        {
            panelGone.Clear();
            foreach (KeyValuePair<PlayerRef, byte> kv in PanelMonsters)
            {
                if (kv.Value == 0 || !Here(kv.Key)) panelGone.Add(kv.Key);
            }
            for (int i = 0; i < panelGone.Count; i++)
            {
                PanelMonsters.Remove(panelGone[i]);
            }
        }
        if (!PanelBy.IsNone || Chose == ChoseGaveUp || Now < panelLookAt)
        {
            return;
        }
        panelLookAt = Now + PanelLookEvery;
        if (!PanelRoom(Runner))
        {
            return;
        }
        // the master client first, then by player number (the order they came in)
        PlayerRef master = GillaNetGuard.Master(Runner);
        if (Here(master) && GillaServerPanel.IsVip(Runner, master))
        {
            SetHolder(master, ChoseNone);
            return;
        }
        PlayerRef first = PlayerRef.None;
        foreach (PlayerRef p in Runner.ActivePlayers)
        {
            if (p == master || (!first.IsNone && p.PlayerId >= first.PlayerId)) continue;
            if (GillaServerPanel.IsVip(Runner, p)) first = p;
        }
        if (!first.IsNone)
        {
            SetHolder(first, ChoseNone);
        }
    }
}
