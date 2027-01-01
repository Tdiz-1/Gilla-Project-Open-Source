// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled shipped build (ISIL). Watches who a room's master client gives BE THE MONSTER's
// first monster to (GillaModeRound): the same master giving it to the same player three hunts running (two or
// more players in the room) has rigged the draw. Kept per room (by the room's name). Only a player who isn't
// that master acts on it: it's said in the log, the room is avoided for an hour (GillaModeration.Avoid), a
// toast says so and you're moved to another BE THE MONSTER lobby. A room whose server panel is on with the
// monsters picked on it (GillaModeRound.Chose / PanelOn) isn't watched: its picks are meant. Call it once as
// each hunt starts.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public static class GillaPickWatch
{
    private static readonly Dictionary<string, Watch> rooms = new Dictionary<string, Watch>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        rooms.Clear();
    }

    // Whether this round's first monster looks rigged by the master client (and if so, you've left the room).
    public static bool Rigged(GillaModeRound round)
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (round == null) return false;
        NetworkObject o = round.Object;
        if (o == null) return false;
        NetworkRunner runner = o.Runner;
        if (!runner) return false;
        if (!runner.Exists(o)) return false;
        if (boot == null) return false;
        // The master doesn't watch themselves.
        if (o.HasStateAuthority) return false;
        string room = boot.RoomName;   // the build's NetworkBootstrap.WristDrift
        if (string.IsNullOrEmpty(room)) return false;
        Watch w;
        if (!rooms.TryGetValue(room, out w))
        {
            w = new Watch { lastMaster = -1, lastMonster = -1 };
            rooms[room] = w;
        }
        // Chose bit 4: this round's monsters were picked on the server panel (GillaModeRound.Begin).
        if ((round.Chose & 4) != 0 && round.PanelOn)
        {
            w.lastMaster = -1;
            w.lastMonster = -1;
            w.strikes = 0;
            return false;
        }
        PlayerRef master = o.StateAuthority;
        PlayerRef monster = round.Monster;
        int masterId = master == PlayerRef.None ? -1 : master.PlayerId;
        int monsterId = monster == PlayerRef.None ? -1 : monster.PlayerId;
        if (!w.Hunt(masterId, monsterId, round.Players.Count)) return false;
        Debug.LogWarning(string.Format("[GillaPickWatch] '{0}': its master (player {1}) gave the first monster to player {2} {3} hunts running, ",
            new object[] { room, master.PlayerId, monster.PlayerId, 3 })
            + string.Format("which its draw never does: off to another lobby, kept out of this one for {0:0} min", 60f));
        rooms.Remove(room);
        GillaModeration.Avoid(room, 3600f);   // the build's GillaModeration.RollWave
        GillaToast.Show(0, "LOBBY ERROR", "MOVED YOU TO ANOTHER LOBBY", true);
        boot.JoinLobby(NetworkBootstrap.Lobby.Monster, "");   // the build's NetworkBootstrap.RaiseRig(1, "")
        return true;
    }

    public class Watch
    {
        public int lastMaster = -1;
        public int lastMonster;
        public int strikes;

        // A hunt began: the master then, its first monster, and how many were in it. True once the same master
        // has given the first monster to the same player three hunts running.
        public bool Hunt(int master, int firstMonster, int players)
        {
            int n;
            if (master >= 0 && firstMonster >= 0 && players >= 2 && lastMaster == master && lastMonster == firstMonster)
            {
                n = strikes + 1;
            }
            else
            {
                n = 0;
            }
            lastMonster = firstMonster;
            strikes = n;
            lastMaster = master;
            return n > 1;
        }

        // Starts it over (the server panel took the room).
        public void Panel()
        {
            strikes = 0;
            lastMaster = -1;
        }
    }
}
