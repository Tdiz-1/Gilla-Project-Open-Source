// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Watches BE THE MONSTER's round from the side, on every client that isn't running it, and checks the
// room's master client plays fair: the map is the most voted and one of the three on offer (the room's
// roll: GillaModeRound.Offered), the mode was voted for (or open), every
// player in the room is in the hunt, the monsters are as many as the mode has and are drawn by the
// rules (the due first, then by rounds waited: GillaModeRound.DrawMany), the turns move on as they
// should, a player is only out by the rules (OutChange), your own votes and outs are heard, the hunt
// is as long as it should be and the winner is the right one.
//
// Roll / Index / InOrder make a draw that anyone can repeat (seeded by room, round and what's drawn,
// over the players in player-number order): Expected is the draw a master using them would make. A
// master that draws otherwise is only held to the rules, not to the roll.
//
// What's caught is counted (Caughts / LastCaught), said in the log and handed to GillaBotReport (which
// sends nothing without the server's BotReport function). Nothing is done to the master or the room.
//
// The server panel (GillaModeRound.Panel.cs) may set the map, the mode, the hunt's length and the
// monsters while someone holds it in a private room (or the owner's menu does, anywhere): whatever the
// panel set during the vote (NotePanel) is taken as fair in place of the votes and the draw.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Fusion;
using UnityEngine;

public static class GillaRoundCheck
{
    private const float Settle = 3f;          // after you join or the master changes: just watch
    private const float UnheardAfter = 8f;    // your vote should be in the round by then
    private const float JoinedLately = 4f;    // players newer than this may miss a hunt's start

    public static int Caughts { get; private set; }
    public static string LastCaught { get; private set; } = "";

    private static Watch w;

    private sealed class Pending
    {
        public PlayerRef who;
        public byte value;
        public bool mode;
        public float at;
    }

    private sealed class Watch
    {
        public GillaModeRound round;
        public string room = "";
        public int lastRound = -1;
        public byte lastPhase = 255;
        public PlayerRef master = PlayerRef.None;
        public readonly Dictionary<PlayerRef, byte> turns = new Dictionary<PlayerRef, byte>();
        public readonly Dictionary<PlayerRef, byte> parts = new Dictionary<PlayerRef, byte>();
        public readonly Dictionary<PlayerRef, byte> mapVotes = new Dictionary<PlayerRef, byte>();
        public readonly Dictionary<PlayerRef, byte> modeVotes = new Dictionary<PlayerRef, byte>();
        public readonly HashSet<PlayerRef> saidOut = new HashSet<PlayerRef>();
        public readonly List<Pending> unheard = new List<Pending>();
        public readonly Dictionary<PlayerRef, float> since = new Dictionary<PlayerRef, float>();
        public readonly List<PlayerRef> leftOut = new List<PlayerRef>();
        public float drawAt = -999f;
        public float winnerAt = -999f;
        public float settleUntil;
        public List<PlayerRef> drawPicked = new List<PlayerRef>();
        public Dictionary<PlayerRef, byte> drawTurns = new Dictionary<PlayerRef, byte>();
        public byte winner;
        public bool caught;
        public byte lastMode;
        public float lastModeEnds;
        // what the server panel set during this vote: a bit per map and per mode, the fewest minutes
        // (0: none) and every player it picked as a monster
        public int panelMaps;
        public int panelModes;
        public int panelMinutes;
        public readonly HashSet<PlayerRef> panelPicks = new HashSet<PlayerRef>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Caughts = 0;
        LastCaught = "";
        w = null;
    }

    // A repeatable roll for room, round and what: each call the next number from 0 (in) to 1 (out).
    public static Func<double> Roll(string room, int round, string what)
    {
        ulong s = 14695981039346656037UL;
        string key = (room ?? "") + "|" + round + "|" + (what ?? "");
        for (int i = 0; i < key.Length; i++)
        {
            s ^= key[i];
            s *= 1099511628211UL;
        }
        return () =>
        {
            s += 0x9E3779B97F4A7C15UL;
            ulong z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / 9007199254740992.0);
        };
    }

    public static Func<float> AsFloat(Func<double> roll)
    {
        return () => (float)roll();
    }

    // A whole number from 0 to count-1, by the roll.
    public static int Index(int count, Func<double> roll)
    {
        if (count <= 1 || roll == null) return 0;
        return Mathf.Clamp((int)(roll() * count), 0, count - 1);
    }

    public static string RoomOf(NetworkRunner runner)
    {
        if (runner == null || runner.SessionInfo == null || !runner.SessionInfo.IsValid) return "";
        return runner.SessionInfo.Name ?? "";
    }

    // Players in player-number order: the same on every client.
    public static List<PlayerRef> InOrder(IEnumerable<PlayerRef> players)
    {
        if (players == null) return new List<PlayerRef>();
        return players.Distinct().OrderBy(p => p.PlayerId).ToList();
    }

    // The monsters a master drawing with roll picks from everyone, who had waited turnsBefore.
    public static List<PlayerRef> Expected(IEnumerable<PlayerRef> everyone, IDictionary<PlayerRef, byte> turnsBefore, int monsters, Func<double> roll)
    {
        List<PlayerRef> order = InOrder(everyone);
        Func<PlayerRef, int> waited = p =>
        {
            byte t;
            return turnsBefore != null && turnsBefore.TryGetValue(p, out t) ? t : 1;
        };
        int dueAt = GillaModeRound.DueAfter(order.Count, monsters);
        return GillaModeRound.DrawMany(order, waited, p => waited(p) >= dueAt, n => Index(n, roll), monsters);
    }

    // Whether the chosen one has fewer votes than the most voted.
    public static bool Trails(int[] counts, int chosen)
    {
        if (counts == null || counts.Length == 0) return false;
        if (chosen < 0 || chosen >= counts.Length) return true;
        return counts[chosen] < counts.Max();
    }

    // Whether a player's part may go from one to the other in a hunt of this mode.
    public static bool OutChange(byte mode, byte from, byte to)
    {
        if (from == to) return true;
        if (to == GillaModeRound.PartWhenOut(mode, from)) return true;
        return from == GillaModeRound.Hunter && to == GillaModeRound.Dead;
    }

    public static bool SameTurns(IDictionary<PlayerRef, byte> a, IDictionary<PlayerRef, byte> b)
    {
        if (a == null || b == null) return a == b;
        if (a.Count != b.Count) return false;
        foreach (KeyValuePair<PlayerRef, byte> kv in a)
        {
            byte v;
            if (!b.TryGetValue(kv.Key, out v) || v != kv.Value) return false;
        }
        return true;
    }

    private static Watch For(GillaModeRound r)
    {
        if (w == null || w.round != r)
        {
            w = new Watch();
            w.round = r;
            w.room = r != null ? RoomOf(r.Runner) : "";
            w.settleUntil = Time.unscaledTime + Settle;
        }
        return w;
    }

    // A vote you (or who) sent: it should turn up in the round.
    public static void SawVote(GillaModeRound r, PlayerRef who, byte value, bool mode)
    {
        if (r == null || who.IsNone) return;
        Watch watch = For(r);
        watch.unheard.RemoveAll(p => p.who == who && p.mode == mode);
        if (watch.unheard.Count >= 32) watch.unheard.RemoveAt(0);
        watch.unheard.Add(new Pending { who = who, value = value, mode = mode, at = Time.unscaledTime });
    }

    // Who said they're out of the hunt (you, when you're caught).
    public static void SawOut(GillaModeRound r, PlayerRef who)
    {
        if (r == null || who.IsNone) return;
        For(r).saidOut.Add(who);
    }

    // Each frame the round is followed (GillaMapVote).
    public static void Observe(GillaModeRound r)
    {
        if (r == null || !r.Live || r.Runner == null || !r.Runner.IsRunning) return;
        NetworkRunner runner = r.Runner;
        Watch watch = For(r);
        float now = Time.unscaledTime;
        foreach (PlayerRef p in runner.ActivePlayers)
        {
            if (!watch.since.ContainsKey(p)) watch.since[p] = now;
        }
        PlayerRef master = GillaNetGuard.Master(runner);
        if (master != watch.master)
        {
            watch.master = master;
            watch.settleUntil = now + Settle;
            watch.unheard.Clear();
        }
        try
        {
            Check(r, watch, runner, r.Phase, r.Round, now);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaRoundCheck] " + e.Message);
        }
    }

    private static void Check(GillaModeRound r, Watch watch, NetworkRunner runner, byte phase, int round, float now)
    {
        bool mine = r.Object != null && r.Object.HasStateAuthority;   // you run it: nothing to check
        bool settled = !mine && now >= watch.settleUntil && watch.lastPhase != 255;
        if (phase == GillaModeRound.Hunt && (watch.lastPhase != GillaModeRound.Hunt || round != watch.lastRound))
        {
            if (settled && watch.lastPhase == GillaModeRound.Vote)
            {
                HuntStarted(r, watch, runner, now);
            }
            watch.saidOut.Clear();
            watch.parts.Clear();
            foreach (KeyValuePair<PlayerRef, byte> kv in r.Players) watch.parts[kv.Key] = kv.Value;
            watch.unheard.RemoveAll(p => !p.mode);   // the map vote's over
        }
        else if (phase == GillaModeRound.Hunt)
        {
            PlayerRef me = runner.LocalPlayer;
            foreach (KeyValuePair<PlayerRef, byte> kv in r.Players)
            {
                byte was;
                if (!watch.parts.TryGetValue(kv.Key, out was))
                {
                    watch.parts[kv.Key] = kv.Value;
                    continue;
                }
                if (was == kv.Value) continue;
                watch.parts[kv.Key] = kv.Value;
                if (!settled) continue;
                if (!OutChange(r.Mode, was, kv.Value))
                {
                    Caught(r, Who(runner, kv.Key) + " went from " + PartName(was) + " to " + PartName(kv.Value));
                }
                else if (kv.Key == me && was == GillaModeRound.Alive && !watch.saidOut.Contains(me) && runner.IsPlayerValid(me))
                {
                    Caught(r, "you were put out of the hunt, you weren't caught");
                }
            }
        }
        if (phase == GillaModeRound.Over && watch.lastPhase == GillaModeRound.Hunt)
        {
            watch.winnerAt = now;
            byte expected = Winner(r, watch, runner);
            watch.winner = r.Winner;
            if (settled && expected != r.Winner)
            {
                Caught(r, expected == 0 ? "the hunt was ended early (" + WinnerName(r.Winner) + ")" : WinnerName(r.Winner) + ", but " + WinnerName(expected) + " by the rules");
            }
        }
        if (phase == GillaModeRound.Vote)
        {
            if (watch.lastPhase != GillaModeRound.Vote)
            {
                watch.mapVotes.Clear();
                watch.panelMaps = 0;
                watch.panelModes = 0;
                watch.panelMinutes = 0;
                watch.panelPicks.Clear();
            }
            NotePanel(r, watch, runner);
            foreach (KeyValuePair<PlayerRef, byte> kv in r.Votes) watch.mapVotes[kv.Key] = kv.Value;
            watch.turns.Clear();
            foreach (KeyValuePair<PlayerRef, byte> kv in r.Turns) watch.turns[kv.Key] = kv.Value;
        }
        if (phase != GillaModeRound.Hunt)
        {
            if (r.ModeVotes.Count > 0)
            {
                watch.modeVotes.Clear();
                foreach (KeyValuePair<PlayerRef, byte> kv in r.ModeVotes) watch.modeVotes[kv.Key] = kv.Value;
            }
            if (watch.lastModeEnds > 0f && r.ModeEnds <= 0f)
            {
                // the mode vote settled: the mode is the most voted
                if (settled && watch.modeVotes.Count > 0)
                {
                    int[] counts = Counts(watch.modeVotes, runner, GillaModeRound.Modes);
                    int players = runner.ActivePlayers.Count();
                    if (Trails(counts, r.Mode) && GillaModeRound.ModeAllowed(Array.IndexOf(counts, counts.Max()), players) && !PanelSet(watch.panelModes, r.Mode))
                    {
                        Caught(r, "mode " + r.Mode + " picked with " + counts[Mathf.Clamp(r.Mode, 0, counts.Length - 1)] + " votes, another had " + counts.Max());
                    }
                }
                watch.unheard.RemoveAll(p => p.mode);
            }
        }
        watch.lastModeEnds = r.ModeEnds;
        // your votes should get in
        for (int i = watch.unheard.Count - 1; i >= 0; i--)
        {
            Pending p = watch.unheard[i];
            byte v;
            bool heard = p.mode ? r.ModeVotes.TryGet(p.who, out v) && v == p.value : r.Votes.TryGet(p.who, out v) && v == p.value;
            if (heard)
            {
                watch.unheard.RemoveAt(i);
                continue;
            }
            bool still = p.mode ? phase != GillaModeRound.Hunt : phase == GillaModeRound.Vote;
            if (!still || !runner.IsPlayerValid(p.who))
            {
                watch.unheard.RemoveAt(i);
                continue;
            }
            if (now - p.at < UnheardAfter) continue;
            watch.unheard.RemoveAt(i);
            if (settled && p.at >= watch.settleUntil - Settle)
            {
                Caught(r, (p.mode ? "a mode vote by " : "a map vote by ") + Who(runner, p.who) + " was never counted");
            }
        }
        if (watch.since.Count > 64)
        {
            foreach (PlayerRef gone in watch.since.Keys.Where(k => !runner.IsPlayerValid(k)).ToList()) watch.since.Remove(gone);
        }
        watch.lastPhase = phase;
        watch.lastRound = round;
        watch.lastMode = r.Mode;
    }

    // The hunt began: the map, the mode, who's in it and the draw.
    private static bool HuntStarted(GillaModeRound r, Watch watch, NetworkRunner runner, float now)
    {
        bool fair = true;
        NotePanel(r, watch, runner);
        List<PlayerRef> everyone = InOrder(runner.ActivePlayers);
        int players = everyone.Count;
        // the map's one of the three on offer for this hunt (the room's roll, GillaModeRound.Offered), unless
        // the server panel set it
        if (!PanelSet(watch.panelMaps, r.Map) && !OfferedFor(RoomOf(runner), r.Round, r.Map))
        {
            fair &= !Caught(r, "map " + r.Map + " wasn't one of the maps on offer");
        }
        if (watch.mapVotes.Count > 0 && !PanelSet(watch.panelMaps, r.Map))
        {
            int[] counts = Counts(watch.mapVotes, runner, GillaModeRound.Maps);
            if (Trails(counts, r.Map))
            {
                fair &= !Caught(r, "map " + r.Map + " picked with " + counts[Mathf.Clamp(r.Map, 0, counts.Length - 1)] + " votes, another had " + counts.Max());
            }
        }
        if (!GillaModeRound.ModeAllowed(r.Mode, players))
        {
            fair &= !Caught(r, "mode " + r.Mode + " with only " + players + " players");
        }
        else if (r.Mode != watch.lastMode && r.Mode != GillaModeRound.Classic && watch.modeVotes.Count == 0 && !PanelSet(watch.panelModes, r.Mode))
        {
            fair &= !Caught(r, "mode " + r.Mode + " with nobody voting for it");
        }
        watch.leftOut.Clear();
        foreach (PlayerRef p in everyone)
        {
            float seen;
            if (r.Players.ContainsKey(p)) continue;
            if (watch.since.TryGetValue(p, out seen) && now - seen < JoinedLately) continue;
            watch.leftOut.Add(p);
        }
        if (watch.leftOut.Count > 0)
        {
            fair &= !Caught(r, "left out of the hunt: " + Names(runner, watch.leftOut));
        }
        List<PlayerRef> hunters = Hunters(r, watch);
        int inRound = r.Players.Count;
        int monsters = Mathf.Clamp(GillaModeRound.MonstersFor(r.Mode, inRound), 1, Mathf.Max(1, inRound - 1));
        if (hunters.Count != monsters)
        {
            fair &= !Caught(r, hunters.Count + " monsters for " + inRound + " players, " + monsters + " by the rules");
        }
        else if (!hunters.Contains(r.Monster))
        {
            fair &= !Caught(r, "the monster " + Who(runner, r.Monster) + " isn't hunting");
        }
        Dictionary<PlayerRef, byte> after = new Dictionary<PlayerRef, byte>();
        foreach (KeyValuePair<PlayerRef, byte> kv in r.Turns) after[kv.Key] = kv.Value;
        if (!DrawMatches(r, watch, hunters, after))
        {
            fair = false;
        }
        float length = r.HuntEnds - r.Now;
        float rules = r.HuntLength;
        if (watch.panelMinutes > 0)
        {
            rules = Mathf.Min(rules, watch.panelMinutes * 60f);   // the panel's length
        }
        if (length < rules * 0.5f - 2f)
        {
            fair &= !Caught(r, string.Format("a hunt of {0:0} s, {1:0} s by the rules", length, rules));
        }
        watch.drawAt = now;
        watch.drawPicked = hunters;
        watch.drawTurns = after;
        return fair;
    }

    // Whether the monsters were drawn by the rules, and the turns moved on after.
    private static bool DrawMatches(GillaModeRound r, Watch watch, List<PlayerRef> picked, Dictionary<PlayerRef, byte> after)
    {
        if (watch.turns.Count == 0 || picked == null || picked.Count == 0) return true;   // nothing seen before it
        List<PlayerRef> everyone = InOrder(r.Players.Select(kv => kv.Key));
        Func<PlayerRef, int> waited = p =>
        {
            byte t;
            return watch.turns.TryGetValue(p, out t) ? t : 1;
        };
        int monsters = picked.Count;
        // the server panel picked some of them: the draw isn't the roll's, only the turns are checked
        bool panelPicked = picked.Any(watch.panelPicks.Contains);
        List<PlayerRef> rolled = Expected(everyone, watch.turns, monsters, Roll(watch.room, r.Round, "monsters"));
        if (!panelPicked && rolled.Count == picked.Count && rolled.All(picked.Contains))
        {
            return true;   // a master drawing with the shared roll: exactly as expected
        }
        int dueAt = GillaModeRound.DueAfter(everyone.Count, monsters);
        List<PlayerRef> due = everyone.Where(p => waited(p) >= dueAt).OrderByDescending(waited).ToList();
        if (due.Count > 0 && !panelPicked)
        {
            int take = Mathf.Min(due.Count, monsters);
            int edge = waited(due[take - 1]);
            List<PlayerRef> skipped = due.Where(p => waited(p) > edge && !picked.Contains(p)).ToList();
            int dueIn = picked.Count(p => waited(p) >= edge && due.Contains(p));
            if (skipped.Count > 0 || dueIn < take)
            {
                return !Caught(r, "the due weren't picked first (" + Names(runner: r.Runner, players: skipped.Count > 0 ? skipped : due) + ")");
            }
        }
        bool anyWaiting = everyone.Any(p => !picked.Contains(p) && waited(p) > 0);
        List<PlayerRef> again = picked.Where(p => waited(p) <= 0).ToList();
        if (anyWaiting && again.Count > 0 && due.Count < monsters && !panelPicked)
        {
            return !Caught(r, Names(r.Runner, again) + " a monster again, others were waiting");
        }
        Dictionary<PlayerRef, byte> expectedAfter = new Dictionary<PlayerRef, byte>();
        foreach (PlayerRef p in everyone)
        {
            expectedAfter[p] = picked.Contains(p) ? (byte)0 : (byte)Mathf.Min(waited(p) + 1, 250);
        }
        Dictionary<PlayerRef, byte> afterHere = after.Where(kv => expectedAfter.ContainsKey(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
        if (afterHere.Count == expectedAfter.Count && !SameTurns(expectedAfter, afterHere))
        {
            return !Caught(r, "the turns didn't move on by the rules");
        }
        return true;
    }

    // What the server panel sets now, noted for the hunt's start (only while someone may hold it: a
    // private room, or a holder the owner's menu gave it to who isn't known not to be staff).
    private static void NotePanel(GillaModeRound r, Watch watch, NetworkRunner runner)
    {
        if (!r.PanelOn) return;
        if (!GillaModeRound.PanelRoom(runner))
        {
            NetworkApe holder = NetworkApe.Find(r.PanelBy);
            bool staff = r.PanelBy == runner.LocalPlayer ? GillaServerPanel.YouAreStaff : holder != null && GillaOwned.IsStaff(holder.AccountId) != false;
            if (r.Chose != GillaModeRound.ChoseStaff || !staff) return;
        }
        int map = r.PanelMapNow;
        if (map >= 0 && map < 31) watch.panelMaps |= 1 << map;
        int mode = r.PanelModeNow;
        if (mode >= 0 && mode < 31) watch.panelModes |= 1 << mode;
        int minutes = r.PanelMinutesNow;
        if (minutes > 0 && (watch.panelMinutes == 0 || minutes < watch.panelMinutes)) watch.panelMinutes = minutes;
        foreach (KeyValuePair<PlayerRef, byte> kv in r.PanelMonsters)
        {
            if (kv.Value != 0) watch.panelPicks.Add(kv.Key);
        }
    }

    // Whether map was on offer for that hunt in that room.
    public static bool OfferedFor(string room, int hunt, int map)
    {
        return Array.IndexOf(GillaModeRound.Offered(room, hunt, GillaModeRound.MapsHere), map) >= 0;
    }

    // Whether the panel set this one (a bit of panelMaps / panelModes).
    private static bool PanelSet(int bits, int which)
    {
        return which >= 0 && which < 31 && (bits & (1 << which)) != 0;
    }

    private static List<PlayerRef> Hunters(GillaModeRound r, Watch watch)
    {
        return InOrder(r.Players.Where(kv => kv.Value == GillaModeRound.Hunter).Select(kv => kv.Key));
    }

    // The winner by the rules, from the round as it ended.
    private static byte Winner(GillaModeRound r, Watch watch, NetworkRunner runner)
    {
        int alive = 0;
        int hunters = 0;
        foreach (KeyValuePair<PlayerRef, byte> kv in r.Players)
        {
            if (!runner.IsPlayerValid(kv.Key)) continue;
            if (kv.Value == GillaModeRound.Alive) alive++;
            else if (kv.Value == GillaModeRound.Hunter) hunters++;
        }
        bool monsterIn = runner.IsPlayerValid(r.Monster) && r.Players.ContainsKey(r.Monster);
        bool timeUp = r.Now >= r.HuntEnds - 2f;
        byte strict = GillaModeRound.Outcome(r.Mode, r.StartApes, alive, hunters, monsterIn, timeUp);
        if (strict == 0 && r.Winner == GillaModeRound.ApesWin && r.Mode == GillaModeRound.Classic && r.Players.TryGet(r.Monster, out byte part) && part == GillaModeRound.Dead)
        {
            return GillaModeRound.ApesWin;   // CLASSIC: the monster went out of it
        }
        if (strict == GillaModeRound.MonsterWins && r.Winner == GillaModeRound.ApesWin && timeUp)
        {
            return GillaModeRound.ApesWin;   // the last ape and the clock together
        }
        return strict;
    }

    private static int[] Counts(Dictionary<PlayerRef, byte> votes, NetworkRunner runner, int n)
    {
        int[] counts = new int[n];
        foreach (KeyValuePair<PlayerRef, byte> kv in votes)
        {
            if (kv.Value < n && runner.IsPlayerValid(kv.Key)) counts[kv.Value]++;
        }
        return counts;
    }

    private static string PartName(byte part)
    {
        switch (part)
        {
            case GillaModeRound.Alive: return "alive";
            case GillaModeRound.Dead: return "out";
            case GillaModeRound.Hunter: return "hunting";
        }
        return part.ToString();
    }

    private static string WinnerName(byte winner)
    {
        return winner == GillaModeRound.MonsterWins ? "the monsters won" : winner == GillaModeRound.ApesWin ? "the apes won" : "nobody's won";
    }

    private static string Who(NetworkRunner runner, PlayerRef p)
    {
        NetworkApe ape = NetworkApe.Find(p);
        string name = ape != null ? ape.PlayerName : "";
        return string.IsNullOrEmpty(name) ? "player " + p.PlayerId : name + " (" + p.PlayerId + ")";
    }

    private static string Names(NetworkRunner runner, IEnumerable<PlayerRef> players)
    {
        if (players == null) return "";
        return string.Join(", ", players.Select(p => Who(runner, p)).ToArray());
    }

    // Something unfair: counted, said, handed on. True (it was caught).
    private static bool Caught(GillaModeRound r, string what)
    {
        Caughts = Caughts + 1;
        LastCaught = what ?? "";
        Watch watch = w;
        NetworkRunner runner = r != null ? r.Runner : null;
        string master = watch != null && runner != null && !watch.master.IsNone ? Who(runner, watch.master) : "?";
        string line = string.Format("[GillaRoundCheck] round {0} in '{1}' (master {2}): {3}", r != null ? r.Round : 0, watch != null ? watch.room : "?", master, what);
        if (watch == null || !watch.caught)
        {
            Debug.LogWarning(line);
            if (watch != null) watch.caught = true;
        }
        else
        {
            Debug.Log(line);
        }
        GillaBotReport.Tell("round", what, "caught", watch != null ? GillaModeration.CodeOf(watch.room) : "", master);
        return true;
    }
}
