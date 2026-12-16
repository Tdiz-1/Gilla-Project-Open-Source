// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Sanity checks for what other players send: how often a player may do a kind of thing (a budget
// that refills), whether a player was near enough to have done it, who the room's master client is,
// and who really holds a networked item (with a moment's grace for hand-overs). Things that fail a
// check are only ignored here (and said in the log now and then): nobody is kicked or reported.
using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public static class GillaNetGuard
{
    public enum Kind
    {
        Pick,
        Scratch,
        Clang,
        Splash,
        Egg,
        Stood,
        Door,
        PutIn,
        Party      // GillaParty's messages (NetworkApe.RPC_Party)
    }

    private struct Budget
    {
        public float left;
        public float at;
    }

    private const float TellEvery = 10f;
    private const float HandOverGrace = 1f;

    private static readonly Dictionary<long, Budget> budgets = new Dictionary<long, Budget>();
    private static PlayerRef master = PlayerRef.None;
    private static int masterFrame = -1;
    private static NetworkRunner masterRunner;
    private static float toldAt = -999f;
    private static float refusedToldAt = -999f;
    private static readonly Dictionary<string, int> ignoredCounts = new Dictionary<string, int>();

    // Takes one from the player's budget for this kind; the budget refills at rate a second up to
    // burst. False when it's empty: the caller ignores the thing.
    public static bool Spend(PlayerRef from, Kind kind, float rate, float burst)
    {
        if (burst < 1f) burst = 1f;
        long key = ((long)from.RawEncoded << 8) | (long)(int)kind;
        float now = Time.unscaledTime;
        Budget b;
        if (!budgets.TryGetValue(key, out b))
        {
            b.left = burst;
            b.at = now;
        }
        else
        {
            b.left = Mathf.Min(burst, b.left + Mathf.Max(0f, now - b.at) * Mathf.Max(0f, rate));
            b.at = now;
        }
        bool ok = b.left >= 1f;
        if (ok) b.left -= 1f;
        budgets[key] = b;
        if (budgets.Count > 2048) budgets.Clear();   // players come and go; never let it grow
        return ok;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        budgets.Clear();
        ignoredCounts.Clear();
        master = PlayerRef.None;
        masterFrame = -1;
        masterRunner = null;
        toldAt = -999f;
        refusedToldAt = -999f;
    }

    // The room's master client (shared mode), worked out once a frame.
    public static PlayerRef Master(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning) return PlayerRef.None;
        if (runner == masterRunner && masterFrame == Time.frameCount) return master;
        masterRunner = runner;
        masterFrame = Time.frameCount;
        master = PlayerRef.None;
        try
        {
            if (runner.IsSharedModeMasterClient)
            {
                master = runner.LocalPlayer;
            }
            else if (runner.GameMode == GameMode.Shared)
            {
                master = runner.GetMasterClient();
            }
        }
        catch (Exception)
        {
            master = PlayerRef.None;
        }
        return master;
    }

    public static bool IsMaster(NetworkRunner runner, PlayerRef p)
    {
        if (p.IsNone) return false;
        // a master-client object's authority is PlayerRef.MasterClient: whoever's master
        if (p.IsMasterClient) return true;
        return Master(runner) == p;
    }

    // Whether the object belongs to the master client (room things, not a player's own).
    public static bool IsMasters(NetworkObject o)
    {
        if (o == null || o.Runner == null) return false;
        return IsMaster(o.Runner, o.StateAuthority);
    }

    // How many of these the owner has state authority over, not counting self. counts, when given,
    // is filled with how many each player has.
    public static int Owned<T>(List<T> all, T self, PlayerRef owner, Dictionary<PlayerRef, int> counts) where T : NetworkBehaviour
    {
        if (counts != null) counts.Clear();
        if (all == null) return 0;
        int n = 0;
        for (int i = 0; i < all.Count; i++)
        {
            T t = all[i];
            if (t == null || t.Object == null || !t.Object.IsValid) continue;
            PlayerRef by = t.Object.StateAuthority;
            if (counts != null)
            {
                int c;
                counts.TryGetValue(by, out c);
                counts[by] = c + 1;
            }
            if (by == owner && !ReferenceEquals(t, self)) n++;
        }
        return n;
    }

    // Something sent to the thing was ignored. Said in the log the first few (most) times for each
    // kind of thing, then at most every 10 seconds.
    public static void Ignore(NetworkBehaviour thing, string what, int most)
    {
        string name = thing != null ? thing.name : "?";
        string key = name + "/" + what;
        int seen;
        ignoredCounts.TryGetValue(key, out seen);
        seen++;
        if (ignoredCounts.Count < 512) ignoredCounts[key] = seen;
        float now = Time.unscaledTime;
        if (seen <= Mathf.Max(1, most) || now - toldAt >= TellEvery)
        {
            toldAt = now;
            Debug.Log("[GillaNetGuard] ignored " + what + " on " + name + (seen > 1 ? " (" + seen + " times)" : ""));
        }
    }

    // A thing turned something down that it shouldn't have been sent. At most every 10 seconds.
    public static void Refuse(NetworkBehaviour thing, string why)
    {
        float now = Time.unscaledTime;
        if (now - refusedToldAt < TellEvery) return;
        refusedToldAt = now;
        Debug.LogWarning("[GillaNetGuard] " + (thing != null ? thing.name : "?") + " refused: " + why);
    }

    // Whether the player's ape (head or a hand) was within reach (plus slack for lag) of the point.
    // A player with no ape here yet is given the benefit of the doubt.
    public static bool Near(PlayerRef from, Vector3 at, float reach, float slack)
    {
        NetworkApe ape = NetworkApe.Find(from);
        if (ape == null) return true;
        float most = Mathf.Max(0f, reach) + Mathf.Max(0f, slack);
        float most2 = most * most;
        if (ape.head != null && (ape.head.position - at).sqrMagnitude <= most2) return true;
        if (ape.leftHand != null && (ape.leftHand.position - at).sqrMagnitude <= most2) return true;
        if (ape.rightHand != null && (ape.rightHand.position - at).sqrMagnitude <= most2) return true;
        return ape.head == null && ape.leftHand == null && ape.rightHand == null;
    }

    // Who holds a networked item (its state authority), remembering the one before for a moment so a
    // hand-over in flight isn't taken for someone else's doing.
    public sealed class Holder
    {
        private PlayerRef now = PlayerRef.None;
        private PlayerRef was = PlayerRef.None;
        private float wasTill;

        public void Watch(NetworkObject o)
        {
            if (o == null || !o.IsValid) return;
            PlayerRef by = o.StateAuthority;
            if (by == now) return;
            was = now;
            wasTill = Time.unscaledTime + HandOverGrace;
            now = by;
        }

        public bool Is(NetworkObject o, PlayerRef from)
        {
            Watch(o);
            if (from.IsNone) return false;
            if (from == now) return true;
            return from == was && Time.unscaledTime < wasTill;
        }
    }

    // One of several of the same thing that's the one in charge (the first still alive), worked out
    // at most once a frame.
    public sealed class Single<T> where T : UnityEngine.Object
    {
        private readonly List<T> all = new List<T>();
        private T current;
        private float seenAt;
        private int frame = -1;

        public void Add(T t)
        {
            if (t != null && !all.Contains(t)) all.Add(t);
            frame = -1;
        }

        public void Remove(T t)
        {
            all.Remove(t);
            if (ReferenceEquals(current, t)) current = null;
            frame = -1;
        }

        public void Clear()
        {
            all.Clear();
            current = null;
            frame = -1;
        }

        public T Current
        {
            get
            {
                if (frame == Time.frameCount) return current;
                frame = Time.frameCount;
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    if (all[i] == null) all.RemoveAt(i);
                }
                T first = all.Count > 0 ? all[0] : null;
                if (!ReferenceEquals(first, current))
                {
                    current = first;
                    seenAt = Time.unscaledTime;
                }
                return current;
            }
        }
    }
}
