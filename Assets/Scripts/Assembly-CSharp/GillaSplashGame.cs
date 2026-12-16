// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public partial class GillaSplashGame : NetworkBehaviour
{
    public const byte Vote = 0;
    public const byte Start = 1;
    public const byte Race = 2;
    public const byte Results = 3;
    public const byte Over = 4;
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

    // Every game spawned on this headset (a room's one; two at once only for a moment while rooms change).
    private static readonly List<GillaSplashGame> games = new List<GillaSplashGame>();

    // The game now: the newest one still on the network.
    public static GillaSplashGame Current
    {
        get
        {
            for (int i = games.Count - 1; i >= 0; i--)
            {
                GillaSplashGame g = games[i];
                if (g == null)
                {
                    games.RemoveAt(i);
                    continue;
                }
                if (g.Live)
                {
                    return g;
                }
            }
            return games.Count > 0 ? games[games.Count - 1] : null;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        games.Clear();
        VoteSeconds = 20f;
        StartSeconds = 6f;
        ResultsSeconds = 6f;
        OverSeconds = 8f;
        FirstRaceSeconds = 90f;
        RaceSecondsLess = 10f;
        LeastRaceSeconds = 40f;
        DarkFromRound = 4;
        KeepGoing = false;
        RaceToTheClock = false;
    }

    public bool Live
    {
        get
        {
            if (Object == null) return false;
            NetworkObject obj = Object;
            if (!obj.Runner) return false;
            return obj.Runner.Exists(obj) /* ? */;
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

    public static int LevelOf(int round)
    {
        if (round < 2) round = 1;
        return (round - 1) % 3;
    }

    public int Level
    {
        get
        {
            int r = Round;
            if (r < 2) r = 1;
            return (r - 1) % 3;
        }
    }

    public static float Dimness(int round)
    {
        int dark = DarkFromRound;
        if (round < dark)
        {
            if (dark - 1 == 1) return 0f;
            float t = ((float)round - 1f) / ((float)(dark - 1) - 1f);
            if (t < 0f) return 0f;
            if (1f < t) return 0.3f;
            return t * 0.3f + 0f;
        }
        else
        {
            if (dark == 7) return 0.55f;
            float t = ((float)round - (float)dark) / (7f - (float)dark);
            if (t < 0f) return 0.55f;
            if (1f < t) return 1f;
            return t * 0.45f + 0.55f;
        }
    }

    public static float RaceSeconds(int round)
    {
        float s = FirstRaceSeconds - RaceSecondsLess * (float)Mathf.Max(round - 1, 0);
        return Mathf.Max(LeastRaceSeconds, s);
    }

    public bool Dark
    {
        get
        {
            if (Round < DarkFromRound) return false;
            return Phase == 1 || Phase == 2 || Phase == 3;
        }
    }

    public bool Tied
    {
        get
        {
            if (Phase == 4)
            {
                return 1 < Count(2) + Count(1);
            }
            return false;
        }
    }

    public override void Spawned()
    {
        games.Remove(this);
        games.Add(this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        games.Remove(this);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Vote(byte map, RpcInfo info = default)
    {
        if (!From(info.Source))
        {
            return;
        }
        if (map < 3 && Phase == 0)
        {
            Votes.Set(info.Source, map);
            if (VoteEnds <= 0f)
            {
                VoteEnds = Now + VoteSeconds;
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Finished(RpcInfo info = default)
    {
        if (!From(info.Source))
        {
            return;
        }
        if (Phase == 2)
        {
            byte state;
            if (Players.TryGet(info.Source, out state) && state == 1)
            {
                Players.Set(info.Source, 2);
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Died(RpcInfo info = default)
    {
        if (!From(info.Source))
        {
            return;
        }
        if (Phase == 2)
        {
            byte state;
            if (Players.TryGet(info.Source, out state) && state == 1)
            {
                Players.Set(info.Source, 4);
            }
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_Stood(int platform, RpcInfo info = default)
    {
        if (Phase == 2)
        {
            bool sinking = Sinking;
            if ((uint)platform < 128 && sinking)
            {
                if (SinkAt[platform] <= 0f)
                {
                    PlayerRef who = info.Source;
                    if (!who.IsNone && !GillaNetGuard.Spend(who, GillaNetGuard.Kind.Stood, 8f, 16f))
                    {
                        return;
                    }
                    if (!StoodOn(who, platform))
                    {
                        GillaNetGuard.Ignore(this, "a platform stood on from afar", 3);
                        return;
                    }
                    SinkAt.Set(platform, Now);
                }
            }
        }
    }

    // Whether the player could be on that platform: in the race, and their ape (head or a hand) over it
    // or at its edge, give or take the lag. A platform not laid out here yet, or a player with no ape
    // here yet, gets the benefit of the doubt.
    private bool StoodOn(PlayerRef p, int platform)
    {
        if (p.IsNone)
        {
            return true;
        }
        if (!InRace(p))
        {
            return false;
        }
        GillaSplashDirector director = GillaSplashDirector.Instance;
        if (director == null)
        {
            return true;
        }
        GillaSinkPlatform found = null;
        var sinkers = director.Sinkers;
        if (sinkers != null)
        {
            for (int i = 0; i < sinkers.Count; i++)
            {
                GillaSinkPlatform s = sinkers[i];
                if (s != null && s.index == platform)
                {
                    found = s;
                    break;
                }
            }
        }
        if (found == null)
        {
            return true;
        }
        NetworkApe ape = NetworkApe.Find(p);
        if (ape == null)
        {
            return true;
        }
        Bounds b = new Bounds(found.transform.position, Vector3.zero);
        bool any = false;
        Collider[] cs = found.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cs.Length; i++)
        {
            if (cs[i] == null)
            {
                continue;
            }
            if (!any)
            {
                b = cs[i].bounds;
                any = true;
            }
            else
            {
                b.Encapsulate(cs[i].bounds);
            }
        }
        if (!any)
        {
            b = new Bounds(found.transform.position, new Vector3(4f, 1f, 4f));
        }
        b.Expand(new Vector3(4f, 6f, 4f));
        bool seen = false;
        if (ape.head != null)
        {
            seen = true;
            if (b.Contains(ape.head.position)) return true;
        }
        if (ape.leftHand != null)
        {
            seen = true;
            if (b.Contains(ape.leftHand.position)) return true;
        }
        if (ape.rightHand != null)
        {
            seen = true;
            if (b.Contains(ape.rightHand.position)) return true;
        }
        return !seen;
    }

    // Something sent by a player who's in the room (each of these only ever sets their own part, so
    // sending it again does nothing more).
    private bool From(PlayerRef p)
    {
        if (p.IsNone)
        {
            return true;
        }
        return InRoom(p);
    }

    public bool InRace(PlayerRef p)
    {
        bool result = false;
        if (Phase == 2)
        {
            byte state;
            if (Players.TryGet(p, out state))
            {
                result = state == 1;
            }
            else
            {
                result = false;
            }
        }
        return result;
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
