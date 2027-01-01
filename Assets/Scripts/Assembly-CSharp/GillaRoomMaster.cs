// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Who is in charge of the room. The room's master client (shared mode), and, of several copies of the same
// room thing, the one in charge (the master's, lowest network id).
// OPEN SOURCE: this is the room-coordination part of the old GillaNetGuard, moved here as is. The rest of
// GillaNetGuard (rate limits, reach checks, holder/owner policing) was anti-cheat and is gone.
using System.Collections.Generic;
using UnityEngine;
using Fusion;

public static class GillaRoomMaster
{
    // How long a Single keeps its current one after it stopped being the master's.
    private const float SingleGrace = 3f;

    private static NetworkRunner masterRunner;
    private static PlayerRef master;
    private static int masterFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        masterRunner = null;
        masterFrame = -1;
    }

    // The room's master client, worked out once a frame (None when not running).
    public static PlayerRef Master(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning) return PlayerRef.None;
        if (masterFrame == Time.frameCount && masterRunner == runner) return master;
        masterRunner = runner;
        masterFrame = Time.frameCount;
        master = MasterHere(runner) ? runner.LocalPlayer : runner.GetMasterClient();
        if (master.RawEncoded <= 0) master = PlayerRef.None;
        return master;
    }

    public static bool IsMaster(NetworkRunner runner, PlayerRef p)
    {
        if (PlayerRef.None == p) return false;
        return Master(runner) == p;
    }

    // Whether the object belongs to the master client (room things, not a player's own).
    public static bool IsMasters(NetworkObject o)
    {
        if (o == null || !o.Runner || !o.Runner.Exists(o)) return false;
        NetworkRunner runner = o.Runner;
        if (runner == null || !runner.IsRunning) return false;
        if (o.HasStateAuthority) return MasterHere(runner);
        PlayerRef m = Master(runner);
        if (m == PlayerRef.None) return false;
        return o.StateAuthority == m;
    }

    // This client is the master (shared mode) or plays alone.
    private static bool MasterHere(NetworkRunner runner)
    {
        return runner != null && (runner.IsSharedModeMasterClient || runner.GameMode == GameMode.Single);
    }

    // Of several of the same room thing, the one in charge: the master's with the lowest network id. The
    // current one is kept for 3 s after it stops being the master's (the master moving on), and it's worked
    // out at most once a frame.
    public sealed class Single<T> where T : NetworkBehaviour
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
            if (current == t) current = null;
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
                float t = Time.unscaledTime;
                if (current != null)
                {
                    NetworkObject o = current.Object;
                    if (o == null || !o.Runner || !o.Runner.Exists(o)) current = null;
                }
                if (current != null)
                {
                    if (IsMasters(current.Object))
                    {
                        seenAt = t;
                        return current;
                    }
                    if (t - seenAt <= SingleGrace) return current;
                    current = null;
                }
                T best = null;
                for (int i = all.Count - 1; i >= 0; i--)
                {
                    T one = all[i];
                    if (one == null)
                    {
                        all.RemoveAt(i);
                        continue;
                    }
                    if (!IsMasters(one.Object)) continue;
                    if (best == null || IdOf(one) < IdOf(best)) best = one;
                }
                if (best != null)
                {
                    current = best;
                    seenAt = t;
                }
                return current;
            }
        }

        private static uint IdOf(T t)
        {
            NetworkObject o = t.Object;
            return o != null ? o.Id.Raw : 0u;
        }
    }
}
