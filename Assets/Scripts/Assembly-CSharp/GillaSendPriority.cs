// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// How much of your ape's state Fusion should send to each other player: the nearer they are, the higher
// its priority for them (the ones next to you see every move; someone across the map can make do with
// less). Twice a second the Watcher works out each player's distance from your head and gives your
// ape's NetworkObject a PriorityCallback that answers with it; when Fusion is short of room in a packet
// it sends the higher ones first. Asked counts how often Fusion has asked (in Shared mode the room's
// server does the scheduling, so it may never ask: then this costs nothing and changes nothing).
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public static class GillaSendPriority
{
    private const float LookEvery = 0.5f;
    // Leaving a band for a lower one takes this much further than its edge (so it doesn't flicker there).
    private const float Hysteresis = 1.15f;
    // The bands' far edges (m), nearest first: Player, High, Medium, Low; past the last, Lowest.
    private static readonly float[] Bands = { 4f, 10f, 25f, 60f };
    private static readonly PriorityLevel[] Levels =
    {
        PriorityLevel.Player, PriorityLevel.High, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.Lowest
    };

    private static readonly Dictionary<PlayerRef, int> given = new Dictionary<PlayerRef, int>();
    private static NetworkRunner givenOn;
    private static NetworkObject givenFor;
    private static readonly List<PlayerRef> gone = new List<PlayerRef>();

    // How many times Fusion has asked for a priority.
    public static int Asked { get; private set; }

    // The priority (a PriorityLevel) for someone this far away, who had `was` before (-1: nothing yet).
    public static int For(float metres, int was)
    {
        if (float.IsNaN(metres) || float.IsInfinity(metres)) return (int)PriorityLevel.Lowest;
        int band = BandOf(metres);
        if (was >= 0)
        {
            int wasBand = BandOfLevel(was);
            if (band > wasBand)
            {
                // further: only once it's well past the edge
                int eased = BandOf(metres / Hysteresis);
                if (eased < band) band = Mathf.Max(eased, wasBand);
            }
        }
        return (int)Levels[band];
    }

    private static int BandOf(float metres)
    {
        for (int i = 0; i < Bands.Length; i++)
        {
            if (metres < Bands[i]) return i;
        }
        return Levels.Length - 1;
    }

    private static int BandOfLevel(int level)
    {
        for (int i = 0; i < Levels.Length; i++)
        {
            if ((int)Levels[i] == level) return i;
        }
        return Levels.Length - 1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        Asked = 0;
        given.Clear();
        givenOn = null;
        givenFor = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GillaSendPriority");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    private static void Look()
    {
        NetworkApe you = NetworkApe.Local;
        NetworkObject mine = you != null ? you.Object : null;
        NetworkRunner runner = mine != null ? mine.Runner : null;
        if (mine == null || runner == null || !runner.IsRunning || !mine.IsValid)
        {
            if (givenFor != null) givenFor.PriorityCallback = null;
            givenFor = null;
            givenOn = null;
            given.Clear();
            return;
        }
        if (givenOn != runner || givenFor != mine)
        {
            if (givenFor != null && givenFor != mine) givenFor.PriorityCallback = null;
            given.Clear();
            givenOn = runner;
            givenFor = mine;
            mine.PriorityCallback = Priority;
        }
        Vector3 at = you.head != null ? you.head.position : you.transform.position;
        gone.Clear();
        foreach (KeyValuePair<PlayerRef, int> kv in given) gone.Add(kv.Key);
        List<NetworkApe> all = NetworkApe.All;
        for (int i = 0; i < all.Count; i++)
        {
            NetworkApe a = all[i];
            if (a == null || a == you || a.head == null) continue;
            PlayerRef p = a.Owner;
            if (p.IsNone) continue;
            int was;
            if (!given.TryGetValue(p, out was)) was = -1;
            given[p] = For(Vector3.Distance(at, a.head.position), was);
            gone.Remove(p);
        }
        for (int i = 0; i < gone.Count; i++) given.Remove(gone[i]);
    }

    private static PriorityLevel Priority(NetworkObject o, PlayerRef player)
    {
        Asked++;
        int p;
        if (given.TryGetValue(player, out p)) return (PriorityLevel)p;
        return PriorityLevel.Player;
    }

    private class Watcher : MonoBehaviour
    {
        private float next;

        private void Update()
        {
            float now = Time.unscaledTime;
            if (now < next) return;
            next = now + LookEvery;
            Look();
        }
    }
}
