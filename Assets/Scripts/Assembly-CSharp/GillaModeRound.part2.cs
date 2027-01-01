// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL / ARM64), not the original source.
// Who's the monster next: everyone in the room has a weight that grows with every round they've waited
// since they were last a monster (Growth, per round); anyone who's waited DueAfter rounds is due, and the
// due go first, longest waited first. DrawMany draws by those weights off a roll (0..1) and moves the waits
// on (a monster back to 0, everyone else one more, at most 127); Chances is each player's share of it.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaModeRound : NetworkBehaviour
{
    // ---- the seeded draw (OPEN SOURCE: moved here from the removed GillaRoundCheck, same results) ----

    private static NetworkRunner roomNameOf;
    private static string roomNameWas = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetRoomName()
    {
        roomNameOf = null;
        roomNameWas = "";
    }

    // A repeatable random roll (0..1) seeded by room, round and what's drawn (FNV-1a hash, splitmix64).
    public static Func<double> SeededRoll(string room, int round, string what)
    {
        string key = string.Concat(new string[] { room, "|", round.ToString(System.Globalization.CultureInfo.InvariantCulture), "|", what });
        ulong s = 0xCBF29CE484222325UL;
        for (int i = 0; i < key.Length; i++)
        {
            s ^= key[i];
            s *= 0x100000001B3UL;
        }
        return () =>
        {
            s += 0x9E3779B97F4A7C15UL;
            ulong z = s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return ((z >> 11) ^ (z >> 42)) * (1.0 / 9007199254740992.0);
        };
    }

    // The same roll as floats.
    public static Func<float> AsFloats(Func<double> roll)
    {
        return () => (float)roll();
    }

    // A whole number 0..count-1 off the roll.
    public static int SeededIndex(int count, Func<double> roll)
    {
        if (count < 2) return 0;
        int v = (int)(roll() * count);
        if (v < 0) return 0;
        return v < count - 1 ? v : count - 1;
    }

    // The room's name off a runner (the last one read when it's the same runner and the session's gone).
    public static string RoomName(NetworkRunner runner)
    {
        try
        {
            if (runner != null)
            {
                SessionInfo info = runner.SessionInfo;
                if (info != null && info.IsValid && !string.IsNullOrEmpty(info.Name))
                {
                    roomNameOf = runner;
                    roomNameWas = info.Name;
                    return roomNameWas;
                }
            }
            if (roomNameOf == runner) return roomNameWas;
            return "";
        }
        catch (Exception)
        {
            return "";
        }
    }

    // The players once each, in player-number order.
    public static List<PlayerRef> InOrder(IEnumerable<PlayerRef> players)
    {
        return players.Distinct().OrderBy(p => p.PlayerId).ToList();
    }

    // The seeded draw of monsters, and the turns after it.
    private static ValueTuple<List<PlayerRef>, Dictionary<PlayerRef, byte>> SeededDraw(IEnumerable<PlayerRef> everyone, IEnumerable<KeyValuePair<PlayerRef, byte>> turns, int monsters, Func<double> roll)
    {
        Dictionary<PlayerRef, int> waited = new Dictionary<PlayerRef, int>();
        HashSet<PlayerRef> due = new HashSet<PlayerRef>();
        foreach (KeyValuePair<PlayerRef, byte> kv in turns)
        {
            waited[kv.Key] = kv.Value & 0x7F;
            if ((kv.Value & 0x80) != 0) due.Add(kv.Key);
        }
        List<PlayerRef> picked = DrawMany(InOrder(everyone), waited, due, roll, monsters);
        Dictionary<PlayerRef, byte> after = new Dictionary<PlayerRef, byte>();
        foreach (KeyValuePair<PlayerRef, int> kv in waited)
        {
            after[kv.Key] = (byte)((due.Contains(kv.Key) ? 0x80 : 0) | Mathf.Max(0, Mathf.Min(kv.Value, 127)));
        }
        return (picked, after);
    }

    // Rounds p has waited (waited holds them; anyone missing has waited one).
    public static int Waited(IDictionary<PlayerRef, int> waited, PlayerRef p)
    {
        int w;
        if (waited.TryGetValue(p, out w))
        {
            return w;
        }
        return 1;
    }

    // How much a player's weight grows a round.
    public static double Growth(int players, int monsters = 1)
    {
        return 1.0 + 2.0 * Math.Max(monsters, 1) / Math.Max(players, 1);
    }

    // A player's weight after waiting rounds (none for a monster of the last round).
    public static double Weight(int rounds, int players, int monsters = 1)
    {
        if (rounds < 1)
        {
            return 0.0;
        }
        return Math.Pow(Growth(players, monsters), Math.Min(rounds, 127) - 1);
    }

    // After how many rounds of waiting a player's due.
    public static int DueAfter(int players, int monsters = 1)
    {
        return (int)Math.Ceiling((double)(Math.Max(players, 1) * 1.25f / Math.Max(monsters, 1)));
    }

    // Each player's chance (0..1) of being one of the next monsters.
    public static Dictionary<PlayerRef, float> Chances(IEnumerable<PlayerRef> everyone, Func<PlayerRef, int> waitedOf, Func<PlayerRef, bool> dueOf, int monsters = 1)
    {
        Dictionary<PlayerRef, float> result = new Dictionary<PlayerRef, float>();
        List<PlayerRef> all = everyone.Distinct().ToList();
        if (all.Count == 0)
        {
            return result;
        }
        int n = all.Count;
        int k = monsters < 1 ? 1 : Math.Min(monsters, n);
        int[] waits = all.Select(waitedOf).ToArray();
        bool[] dues = all.Select(dueOf).ToArray();
        double[] weights = waits.Select(w => Weight(w, n, k)).ToArray();
        double[] share = new double[n];
        bool[] taken = new bool[n];
        Picks(waits, dues, weights, taken, 1.0, k, share);
        for (int i = 0; i < n; i++)
        {
            result[all[i]] = (float)share[i];
        }
        return result;
    }

    // Spreads reach over who can be drawn next (the longest-waited due first), then on down for each further pick.
    private static void Picks(int[] waits, bool[] dues, double[] weights, bool[] taken, double reach, int picks, double[] share)
    {
        int left = 0;
        int most = Longest(waits, dues, taken, ref left);
        if (left == 0)
        {
            return;
        }
        double total = 0.0;
        for (int i = 0; i < waits.Length; i++)
        {
            if (!taken[i]) total += Pull(waits, dues, weights, most, i);
        }
        double even = reach / left;
        for (int i = 0; i < waits.Length; i++)
        {
            if (taken[i]) continue;
            double p = total > 0.0 ? Pull(waits, dues, weights, most, i) * reach / total : even;
            if (p <= 0.0) continue;
            share[i] += p;
            if (picks < 2) continue;
            taken[i] = true;
            Picks(waits, dues, weights, taken, p, picks - 1, share);
            taken[i] = false;
        }
    }

    // The longest wait among the due still to draw (-1: none due); left: how many are still to draw.
    private static int Longest(int[] waits, bool[] dues, bool[] taken, ref int left)
    {
        left = 0;
        int most = -1;
        for (int i = 0; i < waits.Length; i++)
        {
            if (taken[i]) continue;
            left++;
            if (dues[i]) most = Math.Max(most, waits[i]);
        }
        return most;
    }

    // How hard player i pulls on the next draw: with someone due, only the longest-waited due; else the weight.
    private static double Pull(int[] waits, bool[] dues, double[] weights, int most, int i)
    {
        if (most >= 0)
        {
            return dues[i] && waits[i] == most ? 1.0 : 0.0;
        }
        return weights[i];
    }

    // Draws monsters players off the roll; waited and due are moved on for the next round.
    public static List<PlayerRef> DrawMany(List<PlayerRef> everyone, Dictionary<PlayerRef, int> waited, HashSet<PlayerRef> due, Func<double> roll, int monsters)
    {
        List<PlayerRef> picked = new List<PlayerRef>();
        List<PlayerRef> all = everyone.Distinct().ToList();
        if (all.Count == 0)
        {
            return picked;
        }
        int n = all.Count;
        int k = monsters < 1 ? 1 : Math.Min(monsters, n);
        int[] waits = all.Select(p => Waited(waited, p)).ToArray();
        bool[] dues = all.Select(due.Contains).ToArray();
        double[] weights = waits.Select(w => Weight(w, n, k)).ToArray();
        bool[] taken = new bool[n];
        for (int draw = 0; draw < k; draw++)
        {
            int left = 0;
            int most = Longest(waits, dues, taken, ref left);
            if (left == 0)
            {
                break;
            }
            double total = 0.0;
            for (int i = 0; i < n; i++)
            {
                if (!taken[i]) total += Pull(waits, dues, weights, most, i);
            }
            int pick = -1;
            if (total > 0.0)
            {
                double r = roll() * total;
                double cum = 0.0;
                for (int i = 0; i < n; i++)
                {
                    if (taken[i]) continue;
                    double pull = Pull(waits, dues, weights, most, i);
                    if (pull <= 0.0) continue;
                    pick = i;
                    cum += pull;
                    if (r < cum) break;
                }
            }
            else
            {
                int at = (int)(roll() * left);
                if (at > left - 1) at = left - 1;
                if (at < 0) at = 0;
                for (int i = 0; i < n; i++)
                {
                    if (taken[i]) continue;
                    if (at == 0)
                    {
                        pick = i;
                        break;
                    }
                    at--;
                }
            }
            if (pick < 0)
            {
                break;
            }
            taken[pick] = true;
            picked.Add(all[pick]);
        }
        int dueAt = DueAfter(n, k);
        Dictionary<PlayerRef, int> next = all.ToDictionary(p => p, p => picked.Contains(p) ? 0 : Math.Min(Waited(waited, p) + 1, 127));
        List<PlayerRef> nowDue = all.Where(p => !picked.Contains(p) && (due.Contains(p) || next[p] >= dueAt)).ToList();
        waited.Clear();
        foreach (KeyValuePair<PlayerRef, int> kv in next)
        {
            waited[kv.Key] = kv.Value;
        }
        due.Clear();
        foreach (PlayerRef p in nowDue)
        {
            due.Add(p);
        }
        return picked;
    }

    // One monster.
    public static PlayerRef Draw(List<PlayerRef> everyone, Dictionary<PlayerRef, int> waited, HashSet<PlayerRef> due, Func<double> roll)
    {
        List<PlayerRef> picked = DrawMany(everyone, waited, due, roll, 1);
        if (picked.Count > 0)
        {
            return picked[0];
        }
        return PlayerRef.None;
    }

    // Rounds p has waited, off Turns.
    private int WaitedOf(PlayerRef p)
    {
        byte b;
        if (Turns.TryGet(p, out b))
        {
            return b & 0x7F;
        }
        return 1;
    }

    private bool DueOf(PlayerRef p)
    {
        byte b;
        return Turns.TryGet(p, out b) && (b & 0x80) != 0;
    }

    // p's chance (0..1) of being a monster next hunt (the panel's picks: 1 or 0).
    public float MonsterChance(PlayerRef p)
    {
        if (Runner == null)
        {
            return 0f;
        }
        if (PanelPicked >= 1)
        {
            return PanelPicks(p) ? 1f : 0f;
        }
        List<PlayerRef> here = Runner.ActivePlayers.ToList();
        Func<PlayerRef, int> waitedOf = WaitedOf;
        Func<PlayerRef, bool> dueOf = DueOf;
        byte mode = NextMode;
        Dictionary<PlayerRef, float> chances = Chances(here, waitedOf, dueOf, MonstersFor(mode, here.Count));
        float chance;
        return chances.TryGetValue(p, out chance) ? chance : 0f;
    }

    // Whether this room has the players for SHAPESHIFTER.
    public bool MimicOpen
    {
        get
        {
            if (Runner != null)
            {
                return ModeAllowed(Mimic, Runner.ActivePlayers.Count());
            }
            return false;
        }
    }

    // Whether this room has the players for 2 MONSTERS.
    public bool TwoMonstersOpen
    {
        get
        {
            if (Runner != null)
            {
                return ModeAllowed(TwoMonsters, Runner.ActivePlayers.Count());
            }
            return false;
        }
    }

    // How many monsters the next hunt has (the panel's picks if any).
    public int MonstersNext
    {
        get
        {
            if (Runner == null)
            {
                return 1;
            }
            if (PanelPicked > 0)
            {
                return PanelPicked;
            }
            byte mode = NextMode;
            return MonstersFor(mode, Runner.ActivePlayers.Count());
        }
    }

    // Whether someone else is due ahead of p (so p can't be a monster next).
    public bool OthersTurn(PlayerRef p)
    {
        if (Runner == null || PanelPicked != 0 || !Runner.ActivePlayers.Contains(p))
        {
            return false;
        }
        IEnumerable<PlayerRef> here = Runner.ActivePlayers;
        Func<PlayerRef, int> waitedOf = WaitedOf;
        Func<PlayerRef, bool> dueOf = DueOf;
        float chance = MonsterChance(p);
        return OthersTurnOf(here, p, waitedOf, dueOf, chance);
    }

    // p's waited a round or more and someone else is due; and p isn't due, or p's chance is none.
    public static bool OthersTurnOf(IEnumerable<PlayerRef> here, PlayerRef p, Func<PlayerRef, int> waitedOf, Func<PlayerRef, bool> dueOf, float chance)
    {
        if (waitedOf(p) < 1)
        {
            return false;
        }
        if (!here.Any(q => q != p && dueOf(q)))
        {
            return false;
        }
        return !dueOf(p) || chance <= 0f;
    }
}
