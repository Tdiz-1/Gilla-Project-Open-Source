// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// BE THE MONSTER's round, run by the room's state authority: a map vote, a hunt, the result. Updated to
// the shipped build's networked layout (Phase, VoteEnds, Votes, Map, Monster, Round, HuntEnds,
// OverEnds, Players, Winner, Turns, Mode, ModeEnds, ModeVotes, StartApes, StartMonsters): game modes
// voted on (Mode / ModeVotes), more than one monster (every hunter is Hunter in Players; Monster is the
// first of them), and fairer monster picks (Turns: rounds each player has waited since they were last
// a monster; the longer, the likelier, and due after DueAfter rounds).
// The server panel (GillaModeRound.Panel.cs, GillaServerPanel) can set the next map, mode, hunt length
// and monsters while someone holds it: MapChosen, SettleMode, HuntLength and PickMonsters go by it then.
// Each map vote offers three of the four maps (GillaModeRound.Offer.cs): only they're voted for and played.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaModeRound : NetworkBehaviour
{
    // Phase
    public const byte Vote = 0;
    public const byte Hunt = 1;
    public const byte Over = 2;
    // Players' parts
    public const byte Alive = 1;
    public const byte Dead = 2;
    public const byte Hunter = 3;
    // Winner
    public const byte MonsterWins = 1;
    public const byte ApesWin = 2;
    // The maps (GillaMapVote.maps, in order): the newer build's four, the hunt's base map, the backrooms,
    // the caves and the school ("HALLS", Mode school 13). The vote, the map's index and the panels go by it.
    public const int Maps = 4;
    // Mode (the newer build calls CLASSIC OneMonster)
    public const byte OneMonster = 0;
    public const byte Classic = OneMonster;
    public const byte Infection = 1;
    public const byte Mimic = 2;
    public const byte TwoMonsters = 3;
    public const int Modes = 4;

    // Least players for each mode: INFECTION 2, MIMIC (shapeshifter) 3, TWO MONSTERS 4 (1 MONSTER: any).
    public static int InfectionLeast = 2;
    public static int MimicLeast = 3;
    public static int TwoMonstersLeast = 4;
    // The mode vote when only CLASSIC is open (fewer than InfectionLeast players): just long enough to see the others locked.
    public static float LockedModeSeconds = 5f;
    public static float VoteSeconds = 20f;
    public static float HuntSeconds = 120f;
    public static float OverSeconds = 6f;
    // How long the mode vote stays open after its first vote (s).
    public static float ModeSeconds = 15f;
    // A big room's hunt: this long, with BigHunt players or more.
    public static float BigHuntSeconds = 180f;
    public static int BigHunt = 8;
    public static int LeastPlayers = 2;
    // Tests: the round never moves on by itself.
    public static bool HeldForTest;
    // From this many players even a CLASSIC round has two monsters (GillaMapVote shows every hunter).
    public static int TwoMonstersFrom = 8;
    // The most monsters a round has.
    public const int MostMonsters = 2;
    // Rounds a player new to the room counts as having waited (Turns); the newer build's bit for "due" and
    // its most wait (this project keeps Turns a plain count, capped at 250: GillaRoundCheck checks it so).
    public const int NewcomerWait = 1;
    public const int DueBit = 128;
    public const int MostWait = 127;

    [Networked]
    public byte Phase { get; set; }

    [Networked]
    public float VoteEnds { get; set; }

    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Votes { get; }

    [Networked]
    public byte Map { get; set; }

    [Networked]
    public PlayerRef Monster { get; set; }

    [Networked]
    public int Round { get; set; }

    [Networked]
    public float HuntEnds { get; set; }

    [Networked]
    public float OverEnds { get; set; }

    // How long this hunt is (s), fixed as it starts: the panel's length can change during it (for the
    // next one), so how far into the hunt it is goes by this (HuntElapsed).
    [Networked]
    public ushort HuntFor { get; set; }

    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Players { get; }

    [Networked]
    public byte Winner { get; set; }

    // Rounds each player has waited since they were last a monster (0: a monster last round; anyone
    // missing has waited one).
    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Turns { get; }

    [Networked]
    public byte Mode { get; set; }

    [Networked]
    public float ModeEnds { get; set; }

    // The map's been picked and the mode vote is open (the user, 2026-11-30: "after you vote the map its
    // supposed to switch [to] vote a gamemode"): the panels show the modes until ModeEnds, then the hunt.
    [Networked]
    public NetworkBool ModeTime { get; set; }

    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> ModeVotes { get; }

    // How many apes and monsters the hunt began with.
    [Networked]
    public byte StartApes { get; set; }

    [Networked]
    public byte StartMonsters { get; set; }

    // Rounds this copy has seen (runtime only).
    private readonly Dictionary<PlayerRef, int> rounds = new Dictionary<PlayerRef, int>();

    public static GillaModeRound Current { get; private set; }

    public bool Live
    {
        get
        {
            if (Object == null)
            {
                return false;
            }
            NetworkObject obj = Object;
            if (!obj.Runner)
            {
                return false;
            }
            return obj.Runner.Exists(obj);
        }
    }

    public float Now
    {
        get
        {
            if (Runner != null)
            {
                return Runner.SimulationTime;
            }
            return 0f;
        }
    }

    private int InRoomCount
    {
        get { return Runner != null ? Runner.ActivePlayers.Count() : 0; }
    }

    public bool Enough
    {
        get
        {
            if (Runner != null)
            {
                return InRoomCount >= LeastPlayers;
            }
            return false;
        }
    }

    // The mode the next round will be: the mode vote's leader, else the one now.
    public byte NextMode
    {
        get
        {
            if (!Live) return Classic;
            // the server panel's mode, while it has the players for it
            int panel = PanelModeNow;
            if (panel >= 0 && ModeAllowed(panel, InRoomCount)) return (byte)panel;
            int[] counts = ModeCounts();
            if (counts.Max() <= 0) return ModeAllowed(Mode, InRoomCount) ? Mode : Classic;
            byte m = PickMode(counts, n => 0);
            return ModeAllowed(m, InRoomCount) ? m : Classic;
        }
    }

    public float HuntLength
    {
        get
        {
            if (!Live) return HuntSeconds;
            // the server panel's minutes, else the usual for the room
            int minutes = PanelMinutesNow;
            if (minutes > 0) return minutes * 60f;
            int players = StartApes + StartMonsters;
            if (players <= 0) players = InRoomCount;
            return NormalLength(players);
        }
    }

    // How far into the hunt it is (s).
    public float HuntElapsed
    {
        get
        {
            if (!Live) return 0f;
            float length = HuntFor > 0 ? HuntFor : HuntSeconds;
            return length - (HuntEnds - Now);
        }
    }

    public bool MimicOpen { get { return ModeAllowed(Mimic, InRoomCount); } }

    public bool TwoMonstersOpen { get { return ModeAllowed(TwoMonsters, InRoomCount); } }

    // How many monsters the next round will have.
    public int MonstersNext { get { return MonstersFor(NextMode, InRoomCount); } }

    public static int MonstersFor(int players)
    {
        return players >= TwoMonstersFrom && players >= 3 ? MostMonsters : 1;
    }

    public static int MonstersFor(byte mode, int players)
    {
        if (players <= 1) return 1;
        if (mode == TwoMonsters) return players >= TwoMonstersLeast ? MostMonsters : 1;
        if (mode == Classic) return MonstersFor(players);
        return 1;
    }

    public static bool ModeAllowed(int mode, int players)
    {
        switch (mode)
        {
            case Classic: return true;
            case Infection: return players >= InfectionLeast;
            case Mimic: return players >= MimicLeast;
            case TwoMonsters: return players >= TwoMonstersLeast;
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        Current = null;
        InfectionLeast = 2;
        MimicLeast = 3;
        TwoMonstersLeast = 4;
        LockedModeSeconds = 5f;
        VoteSeconds = 20f;
        HuntSeconds = 120f;
        OverSeconds = 6f;
        ModeSeconds = 15f;
        BigHuntSeconds = 180f;
        BigHunt = 8;
        LeastPlayers = 2;
        HeldForTest = false;
        TwoMonstersFrom = 8;
        EveryMapForTest = false;
    }

    public override void Spawned()
    {
        Current = this;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    public override void Render()
    {
        if (Current == null && Live)
        {
            Current = this;
        }
        WatchPick();
    }

    // As each hunt starts: whether the room's master looks to keep picking themselves as the monster
    // (GillaPickWatch). It's only said in the log: nothing is done to anyone.
    private int pickWatchedRound = -1;

    private void WatchPick()
    {
        if (!Live || Phase != Hunt || Round == pickWatchedRound)
        {
            return;
        }
        pickWatchedRound = Round;
        try
        {
            if (GillaPickWatch.Rigged(this))
            {
                Debug.LogWarning("[GillaModeRound] the room's master has picked themselves as the monster hunt after hunt (round " + Round + ")");
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaModeRound] pick watch: " + e.Message);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Vote(byte map, RpcInfo info = default)
    {
        // only a map on offer (one of the vote panels' three)
        if (map < Maps && Phase == Vote && !ModeTime && OnOfferNow(map))
        {
            Votes.Set(info.Source, map);
        }
    }

    // A vote for the next round's mode (open but in a hunt; the vote closes ModeSeconds after it opens).
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_ModeVote(byte mode, RpcInfo info = default)
    {
        if (mode >= Modes || Phase != Vote || !ModeTime) return;
        if (!ModeAllowed(mode, InRoomCount)) return;
        ModeVotes.Set(info.Source, mode);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Out(RpcInfo info = default)
    {
        if (Phase != Hunt) return;
        byte part;
        if (!Players.TryGet(info.Source, out part)) return;
        if (part == Hunter)
        {
            // a monster out of it: the apes win when there are none left (Outcome)
            Players.Set(info.Source, Dead);
            if (info.Source == Monster && Mode == Classic && HuntersIn(PlayerRef.None) == 0)
            {
                End(ApesWin);
            }
            return;
        }
        if (part == Alive)
        {
            Players.Set(info.Source, PartWhenOut(Mode, part));
        }
    }

    // What an ape becomes once they're out: in INFECTION one of the monsters, else dead.
    public static byte PartWhenOut(byte mode, byte part)
    {
        if (part != Alive) return part;
        return mode == Infection ? Hunter : Dead;
    }

    // How many hunters there are in the room, but for besides.
    public int HuntersIn(PlayerRef besides)
    {
        int n = 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in Players)
        {
            if (kv.Value == Hunter && kv.Key != besides && InRoom(kv.Key)) n++;
        }
        return n;
    }

    // Whether p is one of the monsters this hunt.
    public bool Hunting(PlayerRef p)
    {
        if (!Live || Phase != Hunt) return false;
        byte part;
        return Players.TryGet(p, out part) && part == Hunter;
    }

    // MIMIC: the monster goes about as an ape.
    public bool Disguised(PlayerRef p)
    {
        return Hunting(p) && Mode == Mimic;
    }

    // INFECTION: the infected (hunters that weren't the first monster) show their bared eyes.
    public bool BaresEyes(PlayerRef p)
    {
        return Hunting(p) && Mode == Infection && p != Monster;
    }

    // Who's won (0: nobody yet): the apes when no monster's left (or CLASSIC's monster has gone) or the
    // time's up; the monsters when no ape's alive.
    public static byte Outcome(byte mode, int startApes, int alive, int huntersIn, bool monsterIn, bool timeUp)
    {
        if (huntersIn <= 0) return ApesWin;
        if (mode == Classic && !monsterIn) return ApesWin;
        if (startApes > 0 && alive <= 0) return MonsterWins;
        if (timeUp) return ApesWin;
        return 0;
    }

    // The most voted mode (a tie picked by roll).
    public static byte PickMode(int[] counts, Func<int, int> roll)
    {
        if (counts == null || counts.Length == 0) return Classic;
        int most = counts.Max();
        if (most <= 0) return Classic;
        List<int> best = Enumerable.Range(0, counts.Length).Where(i => counts[i] == most).ToList();
        int r = roll != null ? roll(best.Count) : 0;
        return (byte)best[Mathf.Clamp(r, 0, best.Count - 1)];
    }

    public int ModeVotesFor(int mode)
    {
        if (!Live) return 0;
        return ModeVotes.Count(kv => kv.Value == mode && InRoom(kv.Key));
    }

    private int[] ModeCounts()
    {
        int[] counts = new int[Modes];
        foreach (KeyValuePair<PlayerRef, byte> kv in ModeVotes)
        {
            if (kv.Value < Modes && InRoom(kv.Key)) counts[kv.Value]++;
        }
        return counts;
    }

    // (apes, alive): how many began as apes (and aren't monsters now), and how many of them are alive in the room.
    public ValueTuple<int, int> Apes()
    {
        int apes = 0;
        int alive = 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in Players)
        {
            if (kv.Value != Hunter)
            {
                apes++;
                if (kv.Value == Alive)
                {
                    alive += InRoom(kv.Key) ? 1 : 0;
                }
            }
        }
        return new ValueTuple<int, int>(apes, alive);
    }

    public bool IsOut(PlayerRef p)
    {
        bool result = false;
        if (Live)
        {
            byte state;
            if (Players.TryGet(p, out state))
            {
                result = state == Dead;
            }
        }
        return result;
    }

    public int VotesFor(int map)
    {
        if (!Live) return 0;
        return Votes.Count(kv => map == kv.Value && InRoom(kv.Key));
    }

    private bool InRoom(PlayerRef p)
    {
        if (Runner != null)
        {
            return Runner.ActivePlayers.Contains(p);
        }
        return false;
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }
        if (!Object.HasStateAuthority)
        {
            return;
        }
        PanelUpkeep();
        if (HeldForTest)
        {
            return;
        }
        byte phase = Phase;
        if (phase == Over)
        {
            if (Now < OverEnds)
            {
                return;
            }
            Phase = Vote;
            Players.Clear();
            Votes.Clear();
            VoteEnds = 0f;
            ModeTime = false;
            ModeEnds = 0f;
            ModeVotes.Clear();
            return;
        }
        if (phase == Hunt)
        {
            ValueTuple<int, int> counts = Apes();
            byte winner = Outcome(Mode, StartApes, counts.Item2, HuntersIn(PlayerRef.None), InRoom(Monster), Now >= HuntEnds);
            if (winner != 0)
            {
                End(winner);
            }
            return;
        }
        if (phase != Vote)
        {
            return;
        }
        if (!Enough)
        {
            VoteEnds = 0f;
            ModeTime = false;
            ModeEnds = 0f;
            return;
        }
        // the mode vote (after the map's picked): closes at ModeEnds, or once everyone's voted; then the hunt
        if (ModeTime)
        {
            if (PanelModeNow >= 0)
            {
                // the server panel picked the mode (while the vote was open): no waiting for it
                SettleMode();
                ModeTime = false;
                Begin();
                return;
            }
            int inRoom = InRoomCount;
            int voted = ModeVotes.Count(kv => InRoom(kv.Key));
            if (Now < ModeEnds && voted < inRoom)
            {
                return;
            }
            SettleMode();
            ModeTime = false;
            Begin();
            return;
        }
        if (VoteEnds > 0f)
        {
            if (Now < VoteEnds)
            {
                return;
            }
            MapChosen();
            if (PanelModeNow >= 0)
            {
                // the server panel set the mode: no mode vote, straight into the hunt
                SettleMode();
                Begin();
                return;
            }
            // the map's picked: now the mode
            ModeVotes.Clear();
            bool onlyClassic = true;
            for (int m = 1; m < Modes; m++) if (ModeAllowed(m, InRoomCount)) onlyClassic = false;
            ModeEnds = Now + (onlyClassic ? LockedModeSeconds : ModeSeconds);
            ModeTime = true;
            return;
        }
        // the vote's clock starts with the first vote, or at once when the server panel set the map
        if (PanelMapNow < 0 && !Votes.Any(_FixedUpdateNetwork_b__119_0))
        {
            return;
        }
        VoteEnds = Now + VoteSeconds;
    }

    // The mode: the server panel's, else the most voted (a tie at random); nobody voted, CLASSIC.
    private void SettleMode()
    {
        int panel = PanelModeNow;
        byte m = panel >= 0 ? (byte)panel : PickMode(ModeCounts(), n => UnityEngine.Random.Range(0, n));
        Mode = ModeAllowed(m, InRoomCount) ? m : Classic;
        ModeVotes.Clear();
        ModeEnds = 0f;
    }

    // The map: the server panel's, else the most voted of the maps on offer (a tie, or nobody voted: one of
    // them at random).
    private void MapChosen()
    {
        int panel = PanelMapNow;
        if (panel >= 0)
        {
            Votes.Clear();
            VoteEnds = 0f;
            Map = (byte)panel;
            return;
        }
        List<PlayerRef> everyone = Runner.ActivePlayers.ToList();
        int[] counts = new int[Maps];
        foreach (KeyValuePair<PlayerRef, byte> kv in Votes)
        {
            int map = kv.Value;
            if (map < Maps && OnOfferNow(map) && everyone.Contains(kv.Key))
            {
                counts[map]++;
            }
        }
        Votes.Clear();
        VoteEnds = 0f;
        int[] offered = OfferedNow;
        int most = -1;
        List<int> best = new List<int>();
        for (int i = 0; i < offered.Length; i++)
        {
            int m = offered[i];
            if (m < 0 || m >= Maps) continue;
            if (counts[m] > most)
            {
                most = counts[m];
                best.Clear();
            }
            if (counts[m] == most) best.Add(m);
        }
        Map = best.Count > 0 ? (byte)best[UnityEngine.Random.Range(0, best.Count)] : (byte)0;
    }

    private void Begin()
    {
        List<PlayerRef> everyone = Runner.ActivePlayers.ToList();
        if (everyone.Count == 0)
        {
            return;
        }
        if (ModeEnds > 0f)
        {
            SettleMode();
        }
        if (!ModeAllowed(Mode, everyone.Count))
        {
            Mode = Classic;
        }
        int monsters = Mathf.Clamp(MonstersFor(Mode, everyone.Count), 1, Mathf.Max(1, everyone.Count - 1));
        List<PlayerRef> picked = PickMonsters(everyone, monsters);
        Monster = picked.Count > 0 ? picked[0] : default(PlayerRef);
        Players.Clear();
        foreach (PlayerRef p in everyone)
        {
            Players.Set(p, picked.Contains(p) ? Hunter : Alive);
        }
        StartMonsters = (byte)Mathf.Min(picked.Count, 255);
        StartApes = (byte)Mathf.Min(everyone.Count - picked.Count, 255);
        Winner = 0;
        float length = HuntLength;
        HuntEnds = Now + length;
        HuntFor = (ushort)Mathf.Clamp(Mathf.RoundToInt(length), 0, 65535);
        Round = Round + 1;
        Phase = Hunt;
    }

    // This round's monsters: the server panel's picks first, the rest by how long everyone's waited
    // (Turns); Turns moved on for the next (the panel's picks count as having been monsters).
    private List<PlayerRef> PickMonsters(List<PlayerRef> everyone, int monsters)
    {
        int dueAt = DueAfter(everyone.Count, monsters);
        List<PlayerRef> picked = PanelChosen(everyone, monsters);
        if (picked.Count < monsters)
        {
            List<PlayerRef> rest = everyone.Where(p => !picked.Contains(p)).ToList();
            picked.AddRange(DrawMany(rest, WaitedOf, p => WaitedOf(p) >= dueAt, n => UnityEngine.Random.Range(0, n), monsters - picked.Count));
        }
        Dictionary<PlayerRef, byte> next = new Dictionary<PlayerRef, byte>();
        foreach (PlayerRef p in everyone)
        {
            next[p] = picked.Contains(p) ? (byte)0 : (byte)Mathf.Min(WaitedOf(p) + 1, 250);
        }
        Turns.Clear();
        foreach (KeyValuePair<PlayerRef, byte> kv in next)
        {
            Turns.Set(kv.Key, kv.Value);
        }
        foreach (PlayerRef p in everyone)
        {
            int seen;
            rounds.TryGetValue(p, out seen);
            rounds[p] = seen + 1;
        }
        return picked;
    }

    private void End(byte winner)
    {
        Winner = winner;
        OverEnds = Now + OverSeconds;
        Phase = Over;
    }

    private bool _FixedUpdateNetwork_b__119_0(KeyValuePair<PlayerRef, byte> kv)
    {
        return InRoom(kv.Key);
    }
}
