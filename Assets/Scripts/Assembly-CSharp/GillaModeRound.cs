// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64), not the original source.
// BE THE MONSTER's round, run by the room's state authority. Phase: 0 the map vote, 3 the mode vote, 1 the
// hunt, 2 the result. The map vote's clock starts with the first vote (VoteSeconds); then MapChosen picks the
// map (the server panel's, else the most voted on offer, ties and no votes by the room's seeded roll) and
// opens the mode vote (ModeSeconds, or till everyone's picked); Begin picks the mode, the monsters (the
// panel's picks, else PickMonsters' seeded draw by Turns) and starts the hunt. RPC_Out: a player out of it.
// The networked layout (order and capacities) is the build's, so rooms mix with the shipped game.
// Chose is the build's: bits of what the panel set this round (1 the map, 2 the mode, 4 the monsters).
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaModeRound : NetworkBehaviour
{
    // Phase (the build's numbers)
    public const byte Vote = 0;
    public const byte Hunt = 1;
    public const byte Over = 2;
    public const byte ModeVote = 3;
    // Players' parts
    public const byte Alive = 1;
    public const byte Dead = 2;
    public const byte Hunter = 3;
    // Winner
    public const byte MonsterWins = 1;
    public const byte ApesWin = 2;
    // RECOVERY: kept for project callers (not in build) -- the most maps the build's vote and panel take
    // (Votes over 4 are ignored, PanelMap goes to 5, MapsHere is at most 5).
    public const int Maps = 5;
    // Mode (GillaMapVote.ModeLabel: 1 MONSTER, INFECTION, SHAPESHIFTER, 2 MONSTERS)
    public const byte OneMonster = 0;
    public const byte Classic = OneMonster;
    public const byte Infection = 1;
    public const byte Mimic = 2;
    public const byte TwoMonsters = 3;
    public const int Modes = 4;

    // Least players for SHAPESHIFTER and for 2 MONSTERS (1 MONSTER and INFECTION: any).
    public static int MimicLeast = 3;
    public static int TwoMonstersLeast = 4;
    public static float VoteSeconds = 20f;
    public static float HuntSeconds = 180f;
    public static float OverSeconds = 3f;
    // How long the mode vote stays open (s).
    public static float ModeSeconds = 10f;
    // A big room's hunt (BigHunt players or more).
    public static float BigHuntSeconds = 240f;
    // 2 MONSTERS' hunts.
    public static float TwoMonstersHuntSeconds = 120f;
    public static float TwoMonstersBigHuntSeconds = 180f;
    public static int BigHunt = 15;
    public static int LeastPlayers = 2;
    // Tests: a hunt never ends by itself.
    public static bool HeldForTest;
    // From this many players INFECTION starts with two monsters.
    public static int TwoMonstersFrom = 12;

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

    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Players { get; }

    [Networked]
    public byte Winner { get; set; }

    // Each player's turn: the low 7 bits the rounds waited since last a monster, bit 0x80 due.
    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Turns { get; }

    [Networked]
    public byte Mode { get; set; }

    [Networked]
    public float ModeEnds { get; set; }

    [Networked]
    [Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> ModeVotes { get; }

    // How many apes and monsters the hunt began with.
    [Networked]
    public byte StartApes { get; set; }

    [Networked]
    public byte StartMonsters { get; set; }

    // How long this hunt is (s), fixed as it starts.
    [Networked]
    public ushort HuntFor { get; set; }

    // Who holds the server panel (none: free).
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

    // The players picked on the panel as the next monsters.
    [Networked, Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> PanelMonsters => default;

    // What the panel set this round: bit 1 the map, 2 the mode, 4 the monsters.
    [Networked]
    public byte Chose { get; set; }

    // 1: the announcer's off.
    [Networked]
    public byte PanelQuiet { get; set; }

    private static readonly GillaRoomMaster.Single<GillaModeRound> rounds = new GillaRoomMaster.Single<GillaModeRound>();

    public static GillaModeRound Current
    {
        get { return rounds.Current; }
    }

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

    public bool Enough
    {
        get
        {
            if (Runner != null)
            {
                return Runner.ActivePlayers.Count() >= LeastPlayers;
            }
            return false;
        }
    }

    // RECOVERY: kept for project callers (not in build): how far into the hunt it is (s); GillaSonar.
    public float HuntElapsed
    {
        get
        {
            if (!Live) return 0f;
            float length = HuntFor > 0 ? HuntFor : HuntSeconds;
            return length - (HuntEnds - Now);
        }
    }

    // How many monsters a room of players has: two from TwoMonstersFrom players (never more than the room).
    public static int MonstersFor(int players)
    {
        int want = TwoMonstersFrom <= players ? 2 : 1;
        int most = players > 1 ? players : 1;
        return want < most ? want : most;
    }

    // How many monsters a mode has: 2 MONSTERS two (from TwoMonstersLeast), INFECTION by MonstersFor, else one.
    public static int MonstersFor(byte mode, int players)
    {
        int most = players > 1 ? players : 1;
        if (mode == TwoMonsters)
        {
            int want = TwoMonstersLeast <= players ? 2 : 1;
            return want < most ? want : most;
        }
        if (mode == Infection)
        {
            int m = MonstersFor(players);
            int t = m < most ? m : most;
            return m >= 1 ? t : 1;
        }
        return 1 < most ? 1 : most;
    }

    public static bool ModeAllowed(int mode, int players)
    {
        if ((uint)mode > 3u) return false;
        if (mode == TwoMonsters) return TwoMonstersLeast <= players;
        if (mode == Mimic) return MimicLeast <= players;
        return true;
    }

    // RECOVERY: unsure -- the dump keeps no attributes; Fresh resets the statics the way the build's does, so
    // it's taken to run as the domain reloads off (SubsystemRegistration).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        rounds.Clear();
        MimicLeast = 3;
        TwoMonstersLeast = 4;
        ModeSeconds = 10f;
        HeldForTest = false;
        TwoMonstersFrom = 12;
        EveryMapForTest = false;
    }

    public override void Spawned()
    {
        rounds.Add(this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        rounds.Remove(this);
    }

    // Whether this copy may change the round now (the state authority, its object alive).
    private bool Steering()
    {
        // RECOVERY: unsure -- the build tests a runtime flag of the object and calls an unnamed check on it
        // (0x314F488); read as the state authority, which is who runs the round.
        NetworkObject obj = Object;
        return obj != null && obj.IsValid && obj.HasStateAuthority;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Vote(byte map, RpcInfo info = default)
    {
        if (map > 4)
        {
            return;
        }
        if (!Steering())
        {
            return;
        }
        if (Phase == Vote && OnOfferNow(map))
        {
            Votes.Set(info.Source, map);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_ModeVote(byte mode, RpcInfo info = default)
    {
        bool allowed = ModeAllowed(mode, Runner.ActivePlayers.Count());
        if (!Steering())
        {
            return;
        }
        if (Phase == ModeVote && allowed)
        {
            ModeVotes.Set(info.Source, mode);
        }
    }

    // START THE HUNT NOW (the panel): the map's picked if the vote's on, then the mode vote's skipped.
    private void StartNow()
    {
        if (!Enough)
        {
            return;
        }
        if (Phase == Vote)
        {
            MapChosen();
        }
        if (Phase == ModeVote)
        {
            Begin();
        }
    }

    // A player's out of the hunt (killed, or left the map).
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Out(RpcInfo info = default)
    {
        if (Phase != Hunt)
        {
            return;
        }
        byte part;
        if (!Players.TryGet(info.Source, out part) || !Steering())
        {
            return;
        }
        if (Mode != Infection && part == Hunter && HuntersIn(info.Source) == 0)
        {
            // the last monster out: the apes win
            End(ApesWin);
            return;
        }
        Players.Set(info.Source, PartWhenOut(Mode, part));
    }

    // What an ape becomes once they're out: in INFECTION a monster, else dead (a monster out is dead).
    public static byte PartWhenOut(byte mode, byte part)
    {
        return part == Alive && mode == Infection ? Hunter : Dead;
    }

    // How many monsters are in the room, but for besides.
    public int HuntersIn(PlayerRef besides = default(PlayerRef))
    {
        return Players.Count(kv => kv.Value == Hunter && besides != kv.Key && InRoom(kv.Key));
    }

    // Whether p's one of the hunt's monsters (SHAPESHIFTER: only while turned).
    public bool Hunting(PlayerRef p)
    {
        if (!Live || Phase != Hunt || p == PlayerRef.None)
        {
            return false;
        }
        byte part;
        if (!Players.TryGet(p, out part) || part != Hunter)
        {
            return false;
        }
        if (Mode != Mimic)
        {
            return true;
        }
        NetworkApe ape = NetworkApe.Find(p);
        return ape != null && ape.IsMonster;
    }

    // SHAPESHIFTER: the monster going about as an ape.
    public bool Disguised(PlayerRef p)
    {
        if (!Live || Phase != Hunt || Mode != Mimic || p == PlayerRef.None)
        {
            return false;
        }
        byte part;
        if (!Players.TryGet(p, out part) || part != Hunter)
        {
            return false;
        }
        NetworkApe ape = NetworkApe.Find(p);
        return ape == null || !ape.IsMonster;
    }

    // SHAPESHIFTER: everyone still in it shows bared eyes.
    public bool BaresEyes(PlayerRef p)
    {
        if (!Live || Phase != Hunt || Mode != Mimic || p == PlayerRef.None)
        {
            return false;
        }
        byte part;
        return Players.TryGet(p, out part) && part != Dead;
    }

    // Who's won (0: nobody yet). INFECTION: the apes once no monster's left; the others: once the monster's
    // gone. The monsters once every ape is out; the apes when the time's up.
    public static byte Outcome(byte mode, int startApes, int alive, int huntersIn, bool monsterIn, bool timeUp)
    {
        if (mode == Infection)
        {
            if (huntersIn == 0) return ApesWin;
        }
        else if (!monsterIn)
        {
            return ApesWin;
        }
        if (alive == 0 && startApes > 0) return MonsterWins;
        return timeUp ? ApesWin : (byte)0;
    }

    // The most picked mode (a tie by roll, 0..1).
    public static byte PickMode(int[] counts, Func<float> roll)
    {
        int most = counts.Length > 0 ? counts.Max() : 0;
        if (most < 1)
        {
            return 0;
        }
        List<int> best = Enumerable.Range(0, counts.Length).Where(i => counts[i] == most).ToList();
        int at = (int)(roll() * best.Count);
        if (at > best.Count - 1) at = best.Count - 1;
        if (at < 0) at = 0;
        return (byte)best[at];
    }

    public int ModeVotesFor(int mode)
    {
        return ModeVotes.Count(kv => mode == kv.Value && InRoom(kv.Key));
    }

    // Each mode's picks by players in the room, for modes the room has the players for.
    private int[] ModeCounts()
    {
        int[] counts = new int[4];
        int players = Runner != null ? Runner.ActivePlayers.Count() : 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in ModeVotes)
        {
            if (kv.Value > 3) continue;
            if (!InRoom(kv.Key)) continue;
            if (!ModeAllowed(kv.Value, players)) continue;
            counts[kv.Value]++;
        }
        return counts;
    }

    // The mode the next hunt will be: the panel's, else (in the mode vote) the leader (the mode now on a tie).
    public byte NextMode
    {
        get
        {
            if (Live && Phase != Hunt && PanelModeNow >= 0)
            {
                return (byte)PanelModeNow;
            }
            if (!Live || Phase != ModeVote)
            {
                return Mode;
            }
            int[] counts = ModeCounts();
            int most = counts.Max();
            if (most < 1)
            {
                return 0;
            }
            if (Mode <= 3 && counts[Mode] == most)
            {
                return Mode;
            }
            for (int i = 0; i < 4; i++)
            {
                if (counts[i] == most) return (byte)i;
            }
            return 0;
        }
    }

    // (apes, alive): how many aren't monsters (with more than one monster, StartApes), and how many apes are alive here.
    public ValueTuple<int, int> Apes()
    {
        int apes = 0;
        int alive = 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in Players)
        {
            if (kv.Value == Hunter) continue;
            apes++;
            if (kv.Value == Alive)
            {
                alive += InRoom(kv.Key) ? 1 : 0;
            }
        }
        if (StartMonsters > 1)
        {
            apes = StartApes;
        }
        return new ValueTuple<int, int>(apes, alive);
    }

    public float HuntLength
    {
        get
        {
            if (HuntFor != 0)
            {
                return HuntFor;
            }
            return NormalLength(Players.Count, Mode);
        }
    }

    // A hunt's usual length for this many players and mode (s).
    public static float NormalLength(int players, byte mode)
    {
        if (mode == TwoMonsters)
        {
            return BigHunt <= players ? TwoMonstersBigHuntSeconds : TwoMonstersHuntSeconds;
        }
        return BigHunt <= players ? BigHuntSeconds : HuntSeconds;
    }

    // RECOVERY: kept for project callers (not in build): the 1 MONSTER length.
    public static float NormalLength(int players)
    {
        return NormalLength(players, OneMonster);
    }

    public bool IsOut(PlayerRef p)
    {
        if (!Live)
        {
            return false;
        }
        byte state;
        return Players.TryGet(p, out state) && state == Dead;
    }

    public int VotesFor(int map)
    {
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
        if (!Steering())
        {
            return;
        }
        // the panel: a holder who's left, or (on this machine) one who no longer owns VIP, frees it; a pick
        // who's left goes (one a tick)
        if (PanelBy != PlayerRef.None && !InRoom(PanelBy))
        {
            PanelBy = PlayerRef.None;
        }
        if (PanelBy != PlayerRef.None && PanelBy == Runner.LocalPlayer && PanelOn && !GillaServerPanel.YouAreVip)
        {
            PanelBy = PlayerRef.None;
        }
        PlayerRef gone = PlayerRef.None;
        foreach (KeyValuePair<PlayerRef, byte> kv in PanelMonsters)
        {
            if (!InRoom(kv.Key))
            {
                gone = kv.Key;
                break;
            }
        }
        if (gone != PlayerRef.None)
        {
            PanelMonsters.Remove(gone);
        }
        switch (Phase)
        {
            case Vote:
                if (!Enough)
                {
                    VoteEnds = 0f;
                    return;
                }
                if (VoteEnds > 0f)
                {
                    if (Now >= VoteEnds)
                    {
                        MapChosen();
                    }
                    return;
                }
                // the vote's clock starts with the first vote of someone here
                if (Votes.Any(_FixedUpdateNetwork_b__197_0))
                {
                    VoteEnds = Now + VoteSeconds;
                }
                return;
            case Hunt:
            {
                ValueTuple<int, int> apes = Apes();
                int hunters = HuntersIn(PlayerRef.None);
                bool monsterIn = StartMonsters > 1 ? hunters > 0 : InRoom(Monster);
                int startApes = Mode == Infection ? StartApes : apes.Item1;
                byte winner = Outcome(Mode, startApes, apes.Item2, hunters, monsterIn, !(Now < HuntEnds));
                if (winner == 0 || HeldForTest)
                {
                    return;
                }
                End(winner);
                return;
            }
            case Over:
                if (Now < OverEnds)
                {
                    return;
                }
                Phase = Vote;
                Players.Clear();
                Votes.Clear();
                ModeVotes.Clear();
                VoteEnds = 0f;
                return;
            case ModeVote:
                if (!Enough)
                {
                    Phase = Vote;
                    ModeVotes.Clear();
                    ModeEnds = 0f;
                    return;
                }
                if (Now >= ModeEnds || Runner.ActivePlayers.All(_FixedUpdateNetwork_b__197_1))
                {
                    Begin();
                }
                return;
        }
    }

    // The map: the panel's, else the most voted of those on offer (ties, and no votes, by the room's seeded
    // roll); then the mode vote (or, with the panel's mode, straight into the hunt).
    private void MapChosen()
    {
        List<PlayerRef> everyone = Runner.ActivePlayers.ToList();
        int[] offered = OfferedNow;
        int[] counts = new int[5];
        foreach (KeyValuePair<PlayerRef, byte> kv in Votes)
        {
            int map = kv.Value;
            if (map > 4) continue;
            if (!everyone.Contains(kv.Key)) continue;
            if (Array.IndexOf(offered, map) < 0) continue;
            counts[map]++;
        }
        Votes.Clear();
        VoteEnds = 0f;
        if (everyone.Count == 0)
        {
            return;
        }
        Chose = 0;
        if (PanelMapNow >= 0)
        {
            Map = (byte)PanelMapNow;
            Chose = (byte)(Chose | 1);
        }
        else
        {
            int most;
            int[] pool;
            if (offered.Length != 0)
            {
                most = offered.Max(i => counts[i]);
                pool = offered;
            }
            else
            {
                most = 0;
                pool = Enumerable.Range(0, 5).ToArray();
            }
            List<int> best = pool.Where(i => counts[i] == most).ToList();
            Map = (byte)best[SeededIndex(best.Count, SeededRoll(RoomName(Runner), Round + 1, "map"))];
        }
        ModeVotes.Clear();
        if (PanelModeNow >= 0)
        {
            Begin();
            return;
        }
        ModeEnds = Now + ModeSeconds;
        Phase = ModeVote;
    }

    // The hunt: the mode (the panel's, else the most picked by the seeded roll; one the room can't play goes
    // to 1 MONSTER), the monsters (the panel's picks, leaving an ape, else the draw), the length.
    private void Begin()
    {
        List<PlayerRef> everyone = InOrder(Runner.ActivePlayers);
        int[] counts = ModeCounts();
        ModeVotes.Clear();
        ModeEnds = 0f;
        if (everyone.Count == 0)
        {
            Phase = Vote;
            return;
        }
        if (PanelModeNow >= 0)
        {
            Mode = (byte)PanelModeNow;
            Chose = (byte)(Chose | 2);
        }
        else
        {
            Mode = PickMode(counts, AsFloats(SeededRoll(RoomName(Runner), Round + 1, "mode")));
        }
        if (!ModeAllowed(Mode, everyone.Count))
        {
            Mode = 0;
        }
        List<PlayerRef> picked = everyone.Where(PanelPicks).ToList();
        if (picked.Count - everyone.Count >= 0)
        {
            picked.RemoveRange(everyone.Count - 1, picked.Count - everyone.Count + 1);
        }
        if (picked.Count >= 1)
        {
            Chose = (byte)(Chose | 4);
        }
        else
        {
            picked = PickMonsters(everyone, MonstersFor(Mode, everyone.Count));
        }
        Monster = picked.Count > 0 ? picked[0] : PlayerRef.None;
        Players.Clear();
        foreach (PlayerRef p in everyone)
        {
            Players.Set(p, picked.Contains(p) ? Hunter : Alive);
        }
        StartMonsters = (byte)picked.Count;
        StartApes = (byte)Mathf.Max(0, Mathf.Min(everyone.Count - picked.Count, 255));
        Winner = 0;
        float length = PanelMinutesNow != 0 ? PanelMinutesNow * 60f : NormalLength(everyone.Count, Mode);
        HuntFor = (ushort)(int)Math.Round((double)length);
        HuntEnds = Now + HuntFor;
        Round = Round + 1;
        Phase = Hunt;
    }

    // The monsters by the seeded draw, and Turns moved on.
    private List<PlayerRef> PickMonsters(List<PlayerRef> everyone, int monsters)
    {
        ValueTuple<List<PlayerRef>, Dictionary<PlayerRef, byte>> draw = SeededDraw(everyone, Turns, monsters, SeededRoll(RoomName(Runner), Round + 1, "draw"));
        Turns.Clear();
        foreach (KeyValuePair<PlayerRef, byte> kv in draw.Item2)
        {
            Turns.Set(kv.Key, kv.Value);
        }
        return draw.Item1;
    }

    private void End(byte winner)
    {
        Winner = winner;
        OverEnds = Now + OverSeconds;
        Phase = Over;
    }

    private bool _FixedUpdateNetwork_b__197_0(KeyValuePair<PlayerRef, byte> kv)
    {
        return InRoom(kv.Key);
    }

    private bool _FixedUpdateNetwork_b__197_1(PlayerRef p)
    {
        return ModeVotes.ContainsKey(p);
    }
}
