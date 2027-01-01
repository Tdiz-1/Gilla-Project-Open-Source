// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Cpp2IL ISIL + the ARM), not the original source.
// GillaMapVote, following the round: into the hunt at its start (the monster's start spots), out of it,
// the shapeshifter turning, infection, back to the lobby, the sounds.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaMapVote : MonoBehaviour
{
    // Rounds you were in to the end (the hunt's report goes to the cloud).
    public static int RoundsPlayed { get; private set; }

    // The four ways along the floor (Standing feels for walls with them).
    private static readonly Vector3[] Around = new Vector3[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

    // The shapeshifter: the button last frame, when it last turned, where it started.
    private bool mimicWasDown;
    private float mimicSwitchedAt = -10f;
    private Transform mimicStart;

    // How often the shapeshifter turned into the monster, and back (this run).
    public static int Mimicked { get; private set; }

    public static int MimicHid { get; private set; }

    private void Follow(GillaModeRound round)
    {
        if (round == null)
        {
            if (inHunt)
            {
                ComeBack();
            }
            return;
        }
        PlayerRef me = round.Runner.LocalPlayer;
        if (round != seenIn)
        {
            seenIn = round;
            paidRound = -1;
            seenRound = -1;
        }
        if (round.Phase == 1 && round.Round != seenRound)
        {
            seenRound = round.Round;
            if (GillaPickWatch.Rigged(round))
            {
                return;
            }
            if (round.Players.TryGet(me, out byte role))
            {
                bool hunter = role == 3;
                int number = hunter ? MonsterIndex(round, me) : ApeNumber(round, me);
                GoIn(round, hunter, number);
            }
        }
        if (round.Phase == 0 && inHunt)
        {
            ComeBack();
        }
        if (inHunt && round.Phase == 1 && round.Mode == 2 && Hunts(round) && !outOfIt)
        {
            Mimicking();
        }
        if (inHunt && round.Phase == 1 && Hunts(round) && !infected && round.Mode != 2)
        {
            if (MonsterPlayer.IsMonster)
            {
                becameMonster = true;
            }
            else if (becameMonster && !outOfIt)
            {
                // a monster that's stopped being one (it died, or the rig went): out of it
                outOfIt = true;
                round.RPC_Out(default(RpcInfo));
            }
        }
        if (seenPhase != round.Phase)
        {
            if (seenPhase != 255)
            {
                Announce(round);
            }
            seenPhase = round.Phase;
            if (round.Phase == 2 && inHunt && !MonsterPlayer.IsMonster && KillCam.Local != null && !KillCam.Local.Busy)
            {
                KillCam.Local.Heal();
            }
            if (round.Phase == 2)
            {
                PlayedOne(round, me);
            }
        }
        int tick;
        if (round.Phase == 0 && round.VoteEnds > 0f)
        {
            tick = (int)Math.Ceiling(round.VoteEnds - round.Now);
        }
        else if (round.Phase == 3)
        {
            tick = (int)Math.Ceiling(round.ModeEnds - round.Now);
        }
        else
        {
            tick = -1;
        }
        if (tick != lastTick)
        {
            lastTick = tick;
            if ((uint)(tick - 1) <= 4 && tickSound != null && board != null)
            {
                Sfx.Play(new AudioClip[] { tickSound }, board.transform.position, 0.7f, 1f, 1f);
            }
        }
    }

    // A round you were in from its hunt to its end: counted, its report to the cloud.
    private void PlayedOne(GillaModeRound round, PlayerRef me)
    {
        if (round.Round == paidRound || round.Round != seenRound || !round.Players.ContainsKey(me))
        {
            return;
        }
        paidRound = round.Round;
        RoundsPlayed++;
        int step = GillaWinStreak.TakeReport(round, round.Round, out string hunt);
        GillaCloud.RestGrain(step, hunt);
    }

    // Number's spot round a spawn (a sunflower spiral), where it's clear and has a floor; else the spawn.
    public static Vector3 Beside(Vector3 spawn, int number)
    {
        if (number > 0)
        {
            float radius = Mathf.Sqrt(number) * 0.55f;
            float angle = number * 137.5f * 0.017453292f;
            Vector3 p = spawn + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            if (!Physics.Linecast(spawn + Vector3.up * 0.9f, p + Vector3.up * 0.9f, -16133, QueryTriggerInteraction.Ignore))
            {
                if (!Physics.CheckSphere(p + Vector3.up * 0.9f, 0.3f, -16133, QueryTriggerInteraction.Ignore))
                {
                    Vector3 floor = GillaTeleport.FloorUnder(p + Vector3.up * 1.2f, 3f);
                    if ((floor - (p + Vector3.up * 1.2f)).sqrMagnitude >= 1E-10f)
                    {
                        return floor;
                    }
                }
            }
        }
        return spawn;
    }

    // Where monster number (1 on: the first is at the map's monster spawn) starts: the spot furthest from the
    // apes and the monsters already placed, from the map's spare spawns, the doors (either side) and the lights;
    // none 15 m clear: beside the monster spawn.
    public Pose MonsterStart(MapEntry map, int number, int apes)
    {
        Transform spawn = map.monsterSpawn;
        Pose first = new Pose(spawn.position, Quaternion.LookRotation(Flat(spawn.forward), Vector3.up));
        if (number <= 0)
        {
            return first;
        }
        bool together = map.label == "BACKROOMS" && map.apeSpawns.Length > 0 && map.apeSpawns[0] != null;
        List<Vector3> apeAt = new List<Vector3>();
        List<ValueTuple<Vector3, Vector3>> spots = new List<ValueTuple<Vector3, Vector3>>();
        for (int i = 0; i < map.apeSpawns.Length; i++)
        {
            Transform s = map.apeSpawns[i];
            if (s == null)
            {
                continue;
            }
            // the spawns the apes use (all at the first one, together) count as theirs; the rest are spots
            if (together ? i == 0 : i < apes)
            {
                apeAt.Add(s.position);
            }
            else
            {
                spots.Add(new ValueTuple<Vector3, Vector3>(s.position, Flat(s.forward)));
            }
        }
        if (map.apeSpawns.Length != 0 && apeAt.Count == 0 && map.apeSpawns[0] != null)
        {
            apeAt.Add(map.apeSpawns[0].position);
        }
        Transform root = spawn.parent;
        if (root != null)
        {
            foreach (GillaDoor door in GillaDoor.All)
            {
                if (door == null || door.panel == null || !door.transform.IsChildOf(root))
                {
                    continue;
                }
                float[] sides = new float[] { 1f, -1f };
                for (int k = 0; k < sides.Length; k++)
                {
                    Vector3 from = door.Foot + door.Through * (sides[k] * 1.6f) + Vector3.up * 1.2f;
                    Vector3 floor = GillaTeleport.FloorUnder(from, 3f);
                    if (Standing(floor, from, false, out Vector3 at))
                    {
                        spots.Add(new ValueTuple<Vector3, Vector3>(at, Flat(door.Foot - at)));
                    }
                }
            }
            Light[] lights = root.GetComponentsInChildren<Light>();
            int step = Math.Max(1, (int)Math.Ceiling(lights.Length / 96f));
            for (int i = 0; i < lights.Length; i += step)
            {
                Vector3 from = lights[i].transform.position;
                Vector3 floor = GillaTeleport.FloorUnder(from, 10f);
                if (Standing(floor, from, true, out Vector3 at))
                {
                    spots.Add(new ValueTuple<Vector3, Vector3>(at, Vector3.zero));
                }
            }
        }
        List<Vector3> placed = new List<Vector3>();
        placed.Add(spawn.position);
        Pose pose = first;
        for (int n = 1; n <= number; n++)
        {
            int best = -1;
            float bestGap = -1f;
            for (int j = 0; j < spots.Count; j++)
            {
                float gap = float.MaxValue;
                foreach (Vector3 a in apeAt)
                {
                    gap = Math.Min(gap, Vector3.Distance(spots[j].Item1, a));
                }
                foreach (Vector3 a in placed)
                {
                    gap = Math.Min(gap, Vector3.Distance(spots[j].Item1, a));
                }
                if (gap > bestGap)
                {
                    bestGap = gap;
                    best = j;
                }
            }
            if (best < 0 || bestGap < 15f)
            {
                return new Pose(Beside(spawn.position, n), first.rotation);
            }
            Vector3 spot = spots[best].Item1;
            Vector3 facing = spots[best].Item2;
            if (facing == Vector3.zero)
            {
                facing = Clearest(spot);
            }
            pose = new Pose(spot, Quaternion.LookRotation(facing, Vector3.up));
            placed.Add(spot);
            spots.RemoveAt(best);
        }
        return pose;
    }

    // Whether floor (found under from) is somewhere to stand: a floor, room for a body (offWalls: pushed off
    // the walls first), and headroom. at: where.
    private static bool Standing(Vector3 floor, Vector3 from, bool offWalls, out Vector3 at)
    {
        at = floor;
        if (floor == from)
        {
            return false;
        }
        if (offWalls)
        {
            Vector3 push = Vector3.zero;
            Vector3 chest = floor + Vector3.up * 0.9f;
            foreach (Vector3 dir in Around)
            {
                if (Physics.Raycast(chest, dir, out RaycastHit hit, 1f, -16133, QueryTriggerInteraction.Ignore))
                {
                    push -= dir * (1f - hit.distance);
                }
            }
            if (push.sqrMagnitude > 1E-4f)
            {
                Vector3 moved = floor + push;
                if (Physics.Linecast(chest, moved + Vector3.up * 0.9f, -16133, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }
                Vector3 above = moved + Vector3.up * 1.2f;
                Vector3 under = GillaTeleport.FloorUnder(above, 2.5f);
                if (under == above)
                {
                    return false;
                }
                at = under;
            }
            floor = at;
        }
        if (Physics.CheckSphere(floor + Vector3.up * 0.9f, 0.3f, -16133, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        return !Physics.Raycast(at + Vector3.up * 0.1f, Vector3.up, 2.1f, -16133, QueryTriggerInteraction.Ignore);
    }

    // The way along the floor from at with the most room (of eight, up to 30 m).
    private static Vector3 Clearest(Vector3 at)
    {
        Vector3 eye = at + Vector3.up * 1.5f;
        float most = -1f;
        Vector3 way = Vector3.forward;
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            float room = Physics.Raycast(eye, dir, out RaycastHit hit, 30f, -16133, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
            if (room > most)
            {
                most = room;
                way = dir;
            }
        }
        return way;
    }

    // v along the floor, one long (straight up or down: forward).
    private static Vector3 Flat(Vector3 v)
    {
        float sq = v.x * v.x + v.z * v.z;
        if (sq <= 1E-4f)
        {
            return Vector3.forward;
        }
        float mag = Mathf.Sqrt(sq);
        return mag > 1E-5f ? new Vector3(v.x / mag, 0f, v.z / mag) : Vector3.zero;
    }

    // Into the hunt at its start: to your spawn (the monsters to theirs), the monster rig for a hunter.
    private void GoIn(GillaModeRound round, bool hunter, int number)
    {
        MapEntry map = maps.Length > 0 ? maps[Mathf.Min(round.Map, maps.Length - 1)] : null;
        int mode = round.Mode;
        if (mode == 2)
        {
            // the shapeshifter starts among the gillas, like one of them
            number = EveryoneNumber(round, round.Runner.LocalPlayer);
        }
        Transform spawn = null;
        bool exact = true;
        bool noMap = map == null;
        if (!noMap)
        {
            if ((mode == 2 || (!hunter && map.label == "BACKROOMS")) && map.apeSpawns.Length > 0 && map.apeSpawns[0] != null)
            {
                spawn = map.apeSpawns[0];
                exact = false;
            }
            else if (hunter)
            {
                spawn = map.monsterSpawn;
            }
            else if (map.apeSpawns.Length > 0)
            {
                spawn = map.apeSpawns[number % map.apeSpawns.Length];
            }
        }
        if (spawn == null)
        {
            Debug.LogWarning("[GillaMapVote] no spawn in map " + round.Map.ToString());
            return;
        }
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        if (KillCam.Local != null && !KillCam.Local.Busy)
        {
            KillCam.Local.Heal();
        }
        Vector3 feet;
        Vector3 facing;
        if (mode != 2 && hunter && number >= 1)
        {
            Pose start = MonsterStart(map, number, round.StartApes);
            feet = start.position;
            facing = start.forward;
        }
        else
        {
            feet = exact ? spawn.position : Beside(spawn.position, number);
            facing = spawn.forward;
        }
        GillaTeleport.To(feet, facing);
        bool shapeshifter = mode == 2 && hunter;
        mimicStart = shapeshifter ? spawn : null;
        inHunt = true;
        becameMonster = false;
        outOfIt = false;
        infected = false;
        mimicWasDown = mode == 2;
        mimicSwitchedAt = -10f;
        if (KillCam.Local != null)
        {
            if (shapeshifter)
            {
                KillCam.Local.respawnAt = spawn;
            }
            else if (!hunter && mode == 1 && map.monsterSpawn != null)
            {
                KillCam.Local.respawnAt = map.monsterSpawn;
            }
            else
            {
                KillCam.Local.respawnAt = lobby;
            }
        }
        if (hunter && mode != 2 && MonsterPlayer.Local != null)
        {
            int monster = MonsterNumber();
            if (monster >= 1)
            {
                MonsterPlayer.Local.Become(monster);
            }
        }
        string what;
        if (hunter)
        {
            if (mode == 2)
            {
                what = "mimic, a gilla for now";
            }
            else if (round.StartMonsters > 1)
            {
                what = "monster " + (number + 1) + " of " + round.StartMonsters.ToString();
            }
            else
            {
                what = "monster";
            }
        }
        else
        {
            what = "ape " + (number + 1);
        }
        Debug.Log("[GillaMapVote] into " + (noMap ? "?" : map.label) + " as the " + what);
    }

    // The shapeshifter's button's name (on the board, the HUD).
    public static string MimicButtonName
    {
        get { return GillaShapeshiftButton.Name; }
    }

    private static bool MimicButton()
    {
        return GillaShapeshiftButton.Down();
    }

    // The shapeshifter: its button turns it into the monster and back (not quicker than half a second apart).
    private void Mimicking()
    {
        if (!MimicButton())
        {
            mimicWasDown = false;
            return;
        }
        bool was = mimicWasDown;
        mimicWasDown = true;
        if (was)
        {
            return;
        }
        if (KillCam.Local != null && KillCam.Local.Busy)
        {
            return;
        }
        if (MonsterPlayer.Local == null)
        {
            return;
        }
        if (Time.unscaledTime - mimicSwitchedAt < 0.5f)
        {
            return;
        }
        if (MonsterPlayer.IsMonster)
        {
            MonsterPlayer.Local.Become(0);
            if (MonsterPlayer.IsMonster)
            {
                return;
            }
            mimicSwitchedAt = Time.unscaledTime;
            if (KillCam.Local != null)
            {
                KillCam.Local.respawnAt = mimicStart != null ? mimicStart : lobby;
            }
            MimicHid++;
            Debug.Log("[GillaMapVote] the shapeshifter turned back into a gilla");
        }
        else
        {
            int monster = MonsterNumber();
            if (monster < 1)
            {
                return;
            }
            MonsterPlayer.Local.Become(monster);
            if (!MonsterPlayer.IsMonster)
            {
                return;
            }
            mimicSwitchedAt = Time.unscaledTime;
            if (KillCam.Local != null)
            {
                KillCam.Local.respawnAt = lobby;
            }
            Mimicked++;
            Debug.Log("[GillaMapVote] the mimic turned into the monster");
        }
    }

    // Me among everyone in the round (by player id).
    private static int EveryoneNumber(GillaModeRound round, PlayerRef me)
    {
        List<int> ids = new List<int>();
        foreach (KeyValuePair<PlayerRef, byte> kv in round.Players)
        {
            ids.Add(kv.Key.PlayerId);
        }
        ids.Sort();
        return Math.Max(ids.IndexOf(me.PlayerId), 0);
    }

    // In the hunt but out of it (caught, or a monster no more).
    public static bool OutOfHunt
    {
        get { return Instance != null && Instance.inHunt && Instance.outOfIt; }
    }

    // In the hunt and still in it, in this room's round.
    public static bool InHunt
    {
        get
        {
            GillaMapVote me = Instance;
            if (me == null || !me.isActiveAndEnabled || !me.inHunt || me.outOfIt)
            {
                return false;
            }
            GillaModeRound round = GillaModeRound.Current;
            if (round == null || !round.Live || round.Phase != 1)
            {
                return false;
            }
            NetworkBootstrap boot = NetworkBootstrap.Instance;
            if (boot == null || boot.Joining || boot.Kind != NetworkBootstrap.Lobby.Monster)
            {
                return false;
            }
            return boot.Runner != null && boot.Runner.IsRunning && round.Runner == boot.Runner;
        }
    }

    // A hunter in the hunt with gillas still to find.
    public static bool HuntingApes
    {
        get
        {
            GillaMapVote me = Instance;
            if (me == null || !me.inHunt)
            {
                return false;
            }
            GillaModeRound round = GillaModeRound.Current;
            if (round == null || !round.Live || round.Phase != 1 || !Hunts(round))
            {
                return false;
            }
            return round.Apes().Item2 > 0;
        }
    }

    // Back to the lobby: a gilla again, healed, beside the others.
    private void ComeBack()
    {
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        KillCam cam = KillCam.Local;
        if (cam != null && cam.Busy)
        {
            return;
        }
        inHunt = false;
        infected = false;
        if (KillCam.Local != null)
        {
            KillCam.Local.Heal();
            KillCam.Local.respawnAt = null;
        }
        if (lobby == null)
        {
            return;
        }
        float side = -1.6f;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && boot.Runner != null)
        {
            side = (boot.Runner.LocalPlayer.PlayerId % 5 - 2) * 0.8f;
        }
        GillaTeleport.To(lobby.position + side * lobby.right, lobby.forward);
    }

    // Caught (dying): out of the hunt, the body left behind; infected in INFECTION.
    private void OnDying()
    {
        GillaModeRound round = GillaModeRound.Current;
        if (Shapeshifter(round) && (MonsterPlayer.IsMonster || KilledByHunter()))
        {
            ShapeshifterOut(round);
            return;
        }
        if (!inHunt || outOfIt || infected)
        {
            return;
        }
        if (round == null || !round.Live || round.Phase != 1)
        {
            return;
        }
        if (Hunts(round))
        {
            return;
        }
        NetworkApe ape = NetworkApe.Local;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (ape != null && boot != null && boot.tearing != null && boot.tearing.copies != null && boot.tearing.copies.Length != 0)
        {
            ape.LeaveBody();
        }
        if (round.Mode == 1)
        {
            infected = true;
        }
        else
        {
            outOfIt = true;
        }
        round.RPC_Out(default(RpcInfo));
    }

    private void OnDied()
    {
        GillaModeRound round = GillaModeRound.Current;
        if (Shapeshifter(round))
        {
            KillCam cam = KillCam.Local;
            if (cam == null || cam.respawnAt == null || cam.respawnAt == lobby)
            {
                ShapeshifterOut(round);
            }
        }
        if (inHunt && outOfIt && round != null && round.Mode == 2 && MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        if (!inHunt || outOfIt)
        {
            return;
        }
        if (round == null || !round.Live || round.Phase != 1)
        {
            return;
        }
        if (!infected && Hunts(round))
        {
            return;
        }
        if (round.Mode == 1)
        {
            if (!infected)
            {
                infected = true;
                round.RPC_Out(default(RpcInfo));
            }
            Infect(round);
        }
        else
        {
            outOfIt = true;
            round.RPC_Out(default(RpcInfo));
        }
    }

    // Me the shapeshifter, still in the hunt.
    private bool Shapeshifter(GillaModeRound round)
    {
        return inHunt && !outOfIt && round != null && round.Live && round.Phase == 1 && round.Mode == 2 && Hunts(round);
    }

    // Whether a hunter got me (held, or hit).
    private static bool KilledByHunter()
    {
        KillCam cam = KillCam.Local;
        if (cam == null)
        {
            return false;
        }
        if (cam.HeldBy != null)
        {
            return true;
        }
        return cam.Hits > 0;
    }

    private void ShapeshifterOut(GillaModeRound round)
    {
        outOfIt = true;
        if (KillCam.Local != null)
        {
            KillCam.Local.respawnAt = lobby;
        }
        round.RPC_Out(default(RpcInfo));
        Debug.Log("[GillaMapVote] the shapeshifter was killed: out of the hunt, a gilla again");
    }

    // The shapeshifter got out of the map: out of the hunt, back in the lobby. false: not the shapeshifter.
    public static bool ShapeshifterLeftMap()
    {
        GillaMapVote me = Instance;
        GillaModeRound round = GillaModeRound.Current;
        if (me == null || !me.Shapeshifter(round))
        {
            return false;
        }
        me.ShapeshifterOut(round);
        if (MonsterPlayer.IsMonster && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(0);
        }
        if (KillCam.Local != null)
        {
            KillCam.Local.SendHome();
        }
        Debug.Log("[GillaMapVote] the shapeshifter got out of the map and was put back: out of the hunt, a gilla again, in the lobby");
        return true;
    }

    // INFECTION: caught, so back in the map as a monster (beside the monster spawn).
    private void Infect(GillaModeRound round)
    {
        infected = false;
        becameMonster = false;
        MapEntry map = maps.Length > 0 ? maps[Mathf.Min(round.Map, maps.Length - 1)] : null;
        if (KillCam.Local != null)
        {
            KillCam.Local.respawnAt = lobby;
        }
        if (map != null && map.monsterSpawn != null)
        {
            int n = round.Runner != null ? round.Runner.LocalPlayer.PlayerId % 12 + 1 : 1;
            GillaTeleport.To(Beside(map.monsterSpawn.position, n), map.monsterSpawn.forward);
        }
        int monster = MonsterNumber();
        if (monster >= 1 && MonsterPlayer.Local != null)
        {
            MonsterPlayer.Local.Become(monster);
        }
        Debug.Log("[GillaMapVote] infected: back in " + (map == null ? "?" : map.label) + " as the monster");
    }

    // Whether I'm a hunter in the round.
    private static bool Hunts(GillaModeRound round)
    {
        if (round == null || round.Runner == null)
        {
            return false;
        }
        return round.Players.TryGet(round.Runner.LocalPlayer, out byte role) && role == 3;
    }

    // The hunt starting (if you're in it), the gillas winning.
    private void Announce(GillaModeRound round)
    {
        Vector3 at = Camera.main != null ? Camera.main.transform.position : transform.position;
        if (round.Phase == 1 && startSound != null && inHunt)
        {
            Sfx.Play(new AudioClip[] { startSound }, at, 0.9f, 0.95f, 1.05f);
        }
        if (round.Phase == 2 && round.Winner != 1 && apesWinSound != null)
        {
            if (!inHunt && board != null)
            {
                at = board.transform.position;
            }
            Sfx.Play(new AudioClip[] { apesWinSound }, at, 0.8f, 1f, 1f);
        }
    }

    // Me among the hunters: the first monster 0, the rest from 1 (by player id).
    private static int MonsterIndex(GillaModeRound round, PlayerRef me)
    {
        if (round.Monster == me)
        {
            return 0;
        }
        List<int> ids = new List<int>();
        foreach (KeyValuePair<PlayerRef, byte> kv in round.Players)
        {
            if (kv.Value == 3 && kv.Key != round.Monster)
            {
                ids.Add(kv.Key.PlayerId);
            }
        }
        ids.Sort();
        int i = ids.IndexOf(me.PlayerId);
        return i < 0 ? 1 : i + 1;
    }

    // Me among the gillas (by player id).
    private static int ApeNumber(GillaModeRound round, PlayerRef me)
    {
        List<int> ids = new List<int>();
        foreach (KeyValuePair<PlayerRef, byte> kv in round.Players)
        {
            if (kv.Value != 3)
            {
                ids.Add(kv.Key.PlayerId);
            }
        }
        ids.Sort();
        return Math.Max(ids.IndexOf(me.PlayerId), 0);
    }

    // The monster I play: my pick, else monsterName.
    private int MonsterNumber()
    {
        return MonsterChoice.NumberOr(monsterName);
    }
}
