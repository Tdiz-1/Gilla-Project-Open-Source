// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, Cpp2IL ISIL + ARM64).
// DON'T SPLASH's game on the network: the vote for a mode, then rounds of a race over the pools (start,
// race, results) until one is left or no one makes it. The room's master client holds it; everyone else
// sends what they did (finished, died, stood on a platform) by RPC.
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaSplashGame : NetworkBehaviour
{
    // Phases.
    public const byte Vote = 0;
    public const byte Start = 1;
    public const byte Race = 2;
    public const byte Results = 3;
    public const byte Over = 4;
    // What a player is in the game.
    public const byte Racing = 1;
    public const byte Through = 2;
    public const byte Out = 3;
    public const byte Dead = 4;
    public const int Maps = 3;
    public const int Levels = 3;
    public const int MaxRounds = 7;
    public const int MaxPlatforms = 128;
    public static float VoteSeconds = 20f;
    public static float StartSeconds = 6f;
    public static float ResultsSeconds = 6f;
    public static float OverSeconds = 8f;
    public static float FirstRaceSeconds = 90f;
    public static float RaceSecondsLess = 10f;
    public static float LeastRaceSeconds = 40f;
    public static int DarkFromRound = 4;
    public static bool KeepGoing;
    public static bool RaceToTheClock;

    [Networked]
    public byte Phase { get; set; }
    [Networked]
    public float VoteEnds { get; set; }
    [Networked, Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Votes { get; }
    [Networked]
    public byte Map { get; set; }
    [Networked]
    public int Round { get; set; }
    [Networked]
    public int Starts { get; set; }
    [Networked]
    public float PhaseEnds { get; set; }
    [Networked]
    public NetworkBool Sinking { get; set; }
    [Networked, Capacity(24)]
    public NetworkDictionary<PlayerRef, byte> Players { get; }
    [Networked, Capacity(128)]
    public NetworkArray<float> SinkAt { get; }
    [Networked]
    public int Layouts { get; set; }
    [Networked]
    public int PlatformCount { get; set; }
    [Networked, Capacity(128)]
    public NetworkArray<int> Platforms { get; }
    [Networked]
    public int LayoutCheck { get; set; }

    // Every game spawned on this headset; the one in charge is the master's.
    private static readonly GillaRoomMaster.Single<GillaSplashGame> games = new GillaRoomMaster.Single<GillaSplashGame>();

    public static GillaSplashGame Current
    {
        get { return games.Current; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        games.Clear();
    }

    public bool Live
    {
        get
        {
            if (Object == null) return false;
            NetworkObject obj = Object;
            if (!obj.Runner) return false;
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

    // The level (0..2) a round is on: the course goes round the three again and again.
    public static int LevelOf(int round)
    {
        if (round < 2) round = 1;
        return (round - 1) % 3;
    }

    public int Level
    {
        get { return LevelOf(Round); }
    }

    // How dark a round is: up to 0.3 before the dark rounds, then from 0.55 to 1 by the last round.
    public static float Dimness(int round)
    {
        int dark = DarkFromRound;
        if (round < dark)
        {
            int last = dark - 1;
            if (last == 1) return 0f;
            float t = ((float)round - 1f) / ((float)last - 1f);
            if (t < 0f) return 0f;
            if (t > 1f) return 0.3f;
            return t * 0.3f;
        }
        if (dark == 7) return 0.55f;
        float u = (float)(round - dark) / (float)(7 - dark);
        if (u < 0f) u = 0f;
        else if (u > 1f) u = 1f;
        return u * 0.45f + 0.55f;
    }

    public static float RaceSeconds(int round)
    {
        int less = round - 1;
        if (less < 0) less = 0;
        float s = FirstRaceSeconds - RaceSecondsLess * (float)less;
        return Mathf.Max(LeastRaceSeconds, s);
    }

    public bool Dark
    {
        get
        {
            if (Round < DarkFromRound) return false;
            byte phase = Phase;
            return phase == 1 || phase == 2 || phase == 3;
        }
    }

    public bool Tied
    {
        get
        {
            if (Phase != 4) return false;
            return Count(1) + Count(2) > 1;
        }
    }

    // Only one player in the game.
    public bool Solo
    {
        get { return Players.Count == 1; }
    }

    public override void Spawned()
    {
        games.Add(this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        games.Remove(this);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Vote(byte map, RpcInfo info = default)
    {
        if (map > 2 || Phase != 0)
        {
            return;
        }
        Votes.Set(info.Source, map);
        if (VoteEnds > 0f)
        {
            return;
        }
        VoteEnds = Now + VoteSeconds;
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Finished(RpcInfo info = default)
    {
        if (Phase != 2)
        {
            return;
        }
        byte state;
        if (Players.TryGet(info.Source, out state) && state == 1)
        {
            Players.Set(info.Source, 2);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Died(RpcInfo info = default)
    {
        if (Phase != 2)
        {
            return;
        }
        byte state;
        if (Players.TryGet(info.Source, out state) && state == 1)
        {
            Players.Set(info.Source, 4);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Stood(int platform, RpcInfo info = default)
    {
        if (Phase != 2 || !Sinking)
        {
            return;
        }
        bool racing = InRace(info.Source);
        if ((uint)platform > 127u || !racing)
        {
            return;
        }
        if (SinkAt[platform] > 0f)
        {
            return;
        }
        if (platform >= PlatformCount)
        {
            return;
        }
        SinkAt.Set(platform, Now);
    }

    public bool InRace(PlayerRef p)
    {
        if (Phase != 2)
        {
            return false;
        }
        byte state;
        if (!Players.TryGet(p, out state))
        {
            return false;
        }
        return state == 1;
    }

    public int Count(byte part)
    {
        return Players.Count(kv => kv.Value == part && InRoom(kv.Key));
    }

    public int VotesFor(int map)
    {
        return Votes.Count(kv => kv.Value == map && InRoom(kv.Key));
    }

    private bool InRoom(PlayerRef p)
    {
        if (Runner != null)
        {
            return Runner.ActivePlayers.Contains(p);
        }
        return false;
    }
}
