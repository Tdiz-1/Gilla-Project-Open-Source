// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP, Cpp2IL ISIL + ARM64).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Fusion;

public partial class GillaSplashGame : NetworkBehaviour
{
    static GillaSplashGame()
    {
        VoteSeconds = 20f;
        StartSeconds = 6f;
        ResultsSeconds = 6f;
        OverSeconds = 8f;
        FirstRaceSeconds = 90f;
        RaceSecondsLess = 10f;
        LeastRaceSeconds = 40f;
        DarkFromRound = 4;
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
        {
            return;
        }
        byte phase = Phase;
        if (phase == Vote)
        {
            if (VoteEnds <= 0f) return;
            if (Now < VoteEnds) return;
            BeginGame();
            return;
        }
        if (phase == Start)
        {
            if (Now < PhaseEnds) return;
            Phase = Race;
            PhaseEnds = Now + RaceSeconds(Round);
            return;
        }
        if (phase == Race)
        {
            // A sunk platform comes back up after its whole cycle.
            float cycle = SinkCycle(Round, Map == 2);
            if (PlatformCount >= 1)
            {
                for (int i = 0; ; )
                {
                    if (SinkAt[i] > 0f && Now - SinkAt[i] > cycle)
                    {
                        SinkAt.Set(i, 0f);
                    }
                    int count = PlatformCount;
                    if (i > 126) break;
                    i++;
                    if (i >= count) break;
                }
            }
            if (Count(Racing) == 0 && !RaceToTheClock)
            {
                EndRace();
                return;
            }
            if (Now < PhaseEnds) return;
            EndRace();
            return;
        }
        if (phase == Results)
        {
            if (Now < PhaseEnds) return;
            NextRound();
            return;
        }
        if (phase == Over)
        {
            if (Now < PhaseEnds) return;
            Phase = Vote;
            Players.Clear();
            Votes.Clear();
            VoteEnds = 0f;
            ClearSinking();
        }
    }

    private static float SinkCycle(int round, bool deep)
    {
        return GillaSinkPlatform.Cycle(round, deep);
    }

    private void BeginGame()
    {
        List<PlayerRef> active = Runner.ActivePlayers.ToList();
        int[] counts = new int[3];
        foreach (KeyValuePair<PlayerRef, byte> kv in Votes)
        {
            if (kv.Value <= 2 && active.Contains(kv.Key))
            {
                counts[kv.Value]++;
            }
        }
        Votes.Clear();
        VoteEnds = 0f;
        if (active.Count == 0)
        {
            return;
        }
        int most = counts.Max();
        List<int> best = Enumerable.Range(0, 3).Where(i => counts[i] == most).ToList();
        Map = (byte)best[UnityEngine.Random.Range(0, best.Count)];
        Players.Clear();
        foreach (PlayerRef player in active)
        {
            Players.Set(player, Racing);
        }
        Round = 0;
        StartRound();
    }

    private void StartRound()
    {
        Round = Round + 1;
        foreach (KeyValuePair<PlayerRef, byte> kv in Players.ToList())
        {
            if (kv.Value == Through)
            {
                Players.Set(kv.Key, Racing);
            }
        }
        Sinking = Round > 1;
        ClearSinking();
        LayOut();
        Phase = Start;
        PhaseEnds = Now + StartSeconds;
        Starts = Starts + 1;
    }

    private void LayOut()
    {
        GillaSplashDirector director = GillaSplashDirector.Instance;
        List<GillaSplashLayout.Spot> spots;
        if (director != null)
        {
            // Only the kinds this map variant has laid out (GillaSplashModes' shells).
            spots = GillaSplashLayout.Make(director.Halls, Map, Round, new System.Random(), k => director.Laid(Map, k));
        }
        else
        {
            spots = new List<GillaSplashLayout.Spot>();
        }
        int n = spots.Count >= 128 ? 128 : spots.Count;
        for (int i = 0; i < n; i++)
        {
            GillaSplashLayout.Spot spot = spots[i];
            Platforms.Set(i, GillaSplashLayout.Pack(spot));
        }
        PlatformCount = n;
        Layouts = Layouts + 1;
        LayoutCheck = CheckNow();
    }

    // A hash (FNV) of the layout everyone builds, to see a stale one.
    public int CheckNow()
    {
        unchecked
        {
            int hash = ((Layouts * 16777619) ^ PlatformCount) * 16777619 ^ Map;
            if (PlatformCount >= 1)
            {
                for (int i = 0; ; )
                {
                    hash = (Platforms[i] ^ hash) * 16777619;
                    int count = PlatformCount;
                    if (i > 126) break;
                    i++;
                    if (i >= count) break;
                }
            }
            return hash;
        }
    }

    private void EndRace()
    {
        foreach (KeyValuePair<PlayerRef, byte> kv in Players.ToList())
        {
            if (kv.Value == Dead || kv.Value == Racing)
            {
                Players.Set(kv.Key, Out);
            }
        }
        Phase = Results;
        PhaseEnds = Now + ResultsSeconds;
    }

    private void NextRound()
    {
        int through = Count(Through);
        if (through != 0)
        {
            // Playing alone, it goes on till you fail.
            if (Solo)
            {
                StartRound();
                return;
            }
            if (Round <= 6 && (through != 1 || KeepGoing))
            {
                StartRound();
                return;
            }
        }
        Phase = Over;
        PhaseEnds = Now + OverSeconds;
    }

    private void ClearSinking()
    {
        for (int i = 0; i != MaxPlatforms; i++)
        {
            if (SinkAt[i] > 0f)
            {
                SinkAt.Set(i, 0f);
            }
        }
    }
}
