// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Who's the monster next: everyone in the room has a weight that grows with every round they've waited
// since they were last a monster (Growth, per round), a monster of the last round none while there's
// anyone else; anyone who's waited DueAfter rounds is due, and the due go first, longest waited first.
using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;

public partial class GillaModeRound : NetworkBehaviour
{
    // Rounds p has waited (waited holds them; anyone missing has waited one).
    public static int Waited(IDictionary<PlayerRef, int> waited, PlayerRef p)
    {
        int w;
        if (waited != null && waited.TryGetValue(p, out w)) return w;
        return NewcomerWait;
    }

    // How much likelier each round waited makes you: more when few of the room are apes each round.
    public static double Growth(int players, int monsters)
    {
        int apes = Mathf.Max(players - Mathf.Max(monsters, 1), 1);
        return 1.0 + 2.0 * Mathf.Max(monsters, 1) / apes;
    }

    // A player's weight, having waited rounds (none: a monster last round).
    public static double Weight(int rounds, int players, int monsters)
    {
        if (rounds <= 0) return 0.0;
        return Math.Pow(Growth(players, monsters), Math.Min(rounds - 1, 40));
    }

    // After this many rounds' wait you're due: twice your fair share's wait.
    public static int DueAfter(int players, int monsters)
    {
        int k = Mathf.Max(monsters, 1);
        return Mathf.Max(2, Mathf.CeilToInt(2f * Mathf.Max(players, 1) / k));
    }

    // Each player's chance to be one of the monsters.
    public static Dictionary<PlayerRef, double> Chances(IList<PlayerRef> everyone, Func<PlayerRef, int> waitedOf, Func<PlayerRef, bool> dueOf, int monsters)
    {
        Dictionary<PlayerRef, double> chance = new Dictionary<PlayerRef, double>();
        if (everyone == null || everyone.Count == 0) return chance;
        List<PlayerRef> all = everyone.Distinct().ToList();
        int k = Mathf.Clamp(monsters, 1, all.Count);
        List<PlayerRef> due = all.Where(p => dueOf(p)).OrderByDescending(p => waitedOf(p)).ToList();
        int slots = k;
        if (due.Count > 0)
        {
            // the due go first; a tie for the last places shares them
            int take = Mathf.Min(due.Count, k);
            int edge = waitedOf(due[take - 1]);
            List<PlayerRef> sure = due.Where(p => waitedOf(p) > edge).ToList();
            List<PlayerRef> tied = due.Where(p => waitedOf(p) == edge).ToList();
            foreach (PlayerRef p in sure) chance[p] = 1.0;
            int left = take - sure.Count;
            foreach (PlayerRef p in tied) chance[p] = (double)left / tied.Count;
            slots = k - take;
        }
        List<PlayerRef> rest = all.Where(p => !chance.ContainsKey(p)).ToList();
        if (slots <= 0)
        {
            foreach (PlayerRef p in rest) chance[p] = 0.0;
            return chance;
        }
        double sum = rest.Sum(p => Weight(waitedOf(p), all.Count, k));
        if (sum <= 0.0)
        {
            foreach (PlayerRef p in rest) chance[p] = rest.Count > 0 ? Math.Min(1.0, (double)slots / rest.Count) : 0.0;
            return chance;
        }
        foreach (PlayerRef p in rest)
        {
            chance[p] = Math.Min(1.0, slots * Weight(waitedOf(p), all.Count, k) / sum);
        }
        return chance;
    }

    // monsters players, drawn: the due first (longest waited first, ties by roll), then by weight.
    // roll(n) is a random whole number from 0 to n-1.
    public static List<PlayerRef> DrawMany(IList<PlayerRef> everyone, Func<PlayerRef, int> waited, Func<PlayerRef, bool> due, Func<int, int> roll, int monsters)
    {
        List<PlayerRef> picked = new List<PlayerRef>();
        if (everyone == null || everyone.Count == 0) return picked;
        List<PlayerRef> left = everyone.Distinct().ToList();
        int k = Mathf.Clamp(monsters, 1, left.Count);
        int n = left.Count;
        // the due
        List<PlayerRef> dueOnes = left.Where(p => due(p)).ToList();
        while (picked.Count < k && dueOnes.Count > 0)
        {
            int most = dueOnes.Max(p => waited(p));
            List<PlayerRef> longest = dueOnes.Where(p => waited(p) == most).ToList();
            PlayerRef p0 = longest[Mathf.Clamp(roll(longest.Count), 0, longest.Count - 1)];
            picked.Add(p0);
            dueOnes.Remove(p0);
            left.Remove(p0);
        }
        // by weight
        while (picked.Count < k && left.Count > 0)
        {
            double[] w = left.Select(p => Weight(waited(p), n, k)).ToArray();
            double sum = w.Sum();
            int at;
            if (sum <= 0.0)
            {
                at = Mathf.Clamp(roll(left.Count), 0, left.Count - 1);
            }
            else
            {
                double r = Mathf.Clamp(roll(1000000), 0, 999999) / 1000000.0 * sum;
                at = left.Count - 1;
                for (int i = 0; i < w.Length; i++)
                {
                    r -= w[i];
                    if (r < 0.0)
                    {
                        at = i;
                        break;
                    }
                }
            }
            picked.Add(left[at]);
            left.RemoveAt(at);
        }
        return picked;
    }

    public static PlayerRef Draw(IList<PlayerRef> everyone, Func<PlayerRef, int> waited, Func<PlayerRef, bool> due, Func<int, int> roll)
    {
        List<PlayerRef> one = DrawMany(everyone, waited, due, roll, 1);
        return one.Count > 0 ? one[0] : default(PlayerRef);
    }

    private int WaitedOf(PlayerRef p)
    {
        byte w;
        if (Live && Turns.TryGet(p, out w)) return w;
        return NewcomerWait;
    }

    private bool DueOf(PlayerRef p)
    {
        if (Runner == null) return false;
        return WaitedOf(p) >= DueAfter(InRoomCount, MonstersNext);
    }

    // Your chance to be a monster next round (0..1).
    public float MonsterChance(PlayerRef p)
    {
        if (Runner == null || !Live)
        {
            return 0f;
        }
        List<PlayerRef> here = Runner.ActivePlayers.ToList();
        if (!here.Contains(p)) return 0f;
        // the server panel's picks go first: a pick's sure, and nobody else is once they fill the round
        int picked = PanelPicked;
        if (picked > 0)
        {
            if (PanelPicks(p)) return 1f;
            if (picked >= MonstersNext) return 0f;
        }
        Dictionary<PlayerRef, double> chance = Chances(here, WaitedOf, DueOf, MonstersNext);
        double c;
        return chance.TryGetValue(p, out c) ? (float)c : 0f;
    }

    // It's someone else's turn next: p can't be picked, others are due.
    public bool OthersTurn(PlayerRef p)
    {
        if (Runner == null || !Live) return false;
        List<PlayerRef> here = Runner.ActivePlayers.ToList();
        return OthersTurnOf(here, p, WaitedOf, DueOf, MonsterChance(p));
    }

    public static bool OthersTurnOf(IList<PlayerRef> here, PlayerRef p, Func<PlayerRef, int> waitedOf, Func<PlayerRef, bool> dueOf, float chance)
    {
        if (chance > 0f || here == null) return false;
        return here.Any(q => q != p && dueOf(q));
    }
}
