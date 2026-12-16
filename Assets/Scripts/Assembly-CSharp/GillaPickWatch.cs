// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Watches who a room's master client picks as BE THE MONSTER's first monster (GillaModeRound): a master
// who keeps picking themselves, hunt after hunt with others there, has rigged the pick. Kept per room;
// it only says so (Rigged), the caller decides what to do about it. Call it once as each hunt starts.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public static class GillaPickWatch
{
    // Hunts in a row a master can pick themselves before it counts as rigged (with this many there).
    private const int StrikesToRig = 2;
    private const int LeastPlayers = 3;

    private static readonly Dictionary<string, Watch> rooms = new Dictionary<string, Watch>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        rooms.Clear();
    }

    // Whether this round's first monster looks rigged by the master client.
    public static bool Rigged(GillaModeRound round)
    {
        if (round == null || round.Object == null || !round.Object.IsValid) return false;
        NetworkRunner runner = round.Runner;
        if (runner == null || !runner.IsRunning) return false;
        string room = "";
        try
        {
            if (runner.SessionInfo != null && runner.SessionInfo.IsValid) room = runner.SessionInfo.Name ?? "";
        }
        catch (System.Exception)
        {
            room = "";
        }
        Watch w;
        if (!rooms.TryGetValue(room, out w))
        {
            if (rooms.Count > 32) rooms.Clear();
            w = new Watch();
            rooms[room] = w;
        }
        PlayerRef master = GillaNetGuard.Master(runner);
        if (master.IsNone) return w.strikes >= StrikesToRig;
        int players = 0;
        try
        {
            players = round.Players.Count;
        }
        catch (System.Exception)
        {
            players = 0;
        }
        if (w.round == round.Round) return w.strikes >= StrikesToRig;
        w.round = round.Round;
        return w.Hunt(master.PlayerId, round.Monster.IsNone ? -1 : round.Monster.PlayerId, players);
    }

    public class Watch
    {
        public int lastMaster = -1;
        public int lastMonster = -1;
        public int strikes;
        internal int round = int.MinValue;

        // A hunt began: the master then, its first monster, and how many were in it. True once the master
        // has picked themselves too many hunts running.
        public bool Hunt(int master, int firstMonster, int players)
        {
            bool self = master >= 0 && master == firstMonster && players >= LeastPlayers;
            if (master != lastMaster)
            {
                // A new master starts clean.
                strikes = 0;
            }
            if (self)
            {
                strikes++;
            }
            else if (firstMonster >= 0)
            {
                strikes = 0;
            }
            lastMaster = master;
            lastMonster = firstMonster;
            return strikes >= StrikesToRig;
        }
    }
}
