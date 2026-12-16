// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The cave's ore on the network (Assets/GameObject/Gilla_OreField.prefab): which kind is at each of the
// veins' places, the damage counted on it, and when it last changed. The room's master client makes it
// (Keep, from GillaCaveSwitch) and owns it (a master client object, so it moves on with the master): it
// grows the ore back by the veins' rules, counts the hits players send (RPC_Hit, checked: how often, how
// near, how hard); whoever's strike broke an ore drops what it leaves (RPC_Broke: they're in the cave,
// where it's solid). Everyone shows it through GillaOreVeins.
// The newer build's: 384 places (the base cave expansion and the deep mines; Mining 4), places past 255
// (a hit's place sent as a ushort), damage up to a deep growth's (worth many ores: its health that many
// times an ore's, counted as a ushort), and a single hit counting up to 24.
using System.Collections.Generic;
using Fusion;
using UnityEngine;

public class GillaOreField : NetworkBehaviour
{
    public const int Most = 384;
    // The most a single hit counts (the obsidian pick's and a fierce swing's; a little room over that).
    private const int MostPerHit = 24;
    private const float HitsPerSecond = 6f;
    private const float HitsAtOnce = 10f;
    private const float HitReach = 2.5f;
    private const float HitSlack = 1.5f;
    private const float TryEvery = 5f;

    private static readonly List<GillaOreField> fields = new List<GillaOreField>();
    private static float nextTry;
    private float[] ticks;
    private bool hadAuthority;

    [Networked, Capacity(Most)]
    private NetworkArray<byte> Kinds { get; }

    [Networked, Capacity(Most)]
    private NetworkArray<ushort> Damage { get; }

    [Networked, Capacity(Most)]
    private NetworkArray<float> Changed { get; }

    [Networked]
    private NetworkBool Filled { get; set; }

    public static GillaOreField Current
    {
        get
        {
            for (int i = fields.Count - 1; i >= 0; i--)
            {
                if (fields[i] == null) fields.RemoveAt(i);
            }
            for (int i = 0; i < fields.Count; i++)
            {
                if (fields[i].Live) return fields[i];
            }
            return null;
        }
    }

    public bool Live
    {
        get
        {
            if (Object == null) return false;
            if (!Object.Runner) return false;
            return Object.IsValid && Object.Runner.Exists(Object);
        }
    }

    // This copy owns the ore (the master client's).
    public bool Mine
    {
        get { return Live && Object.HasStateAuthority; }
    }

    public float Now
    {
        get
        {
            if (Live && Runner != null) return Runner.SimulationTime;
            return Time.time;
        }
    }

    private float Stamp
    {
        get { return Mathf.Max(Now, 0.001f); }
    }

    public override void Spawned()
    {
        if (!fields.Contains(this)) fields.Add(this);
        hadAuthority = false;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        fields.Remove(this);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        fields.Clear();
        nextTry = 0f;
    }

    private int Places
    {
        get
        {
            GillaOreVeins veins = GillaOreVeins.Instance;
            int n = veins != null && veins.nodes != null ? veins.nodes.Length : Most;
            return Mathf.Min(n, Most);
        }
    }

    public byte KindAt(int i)
    {
        if (!Live || i < 0 || i >= Most) return 0;
        return Kinds.Get(i);
    }

    public int DamageAt(int i)
    {
        if (!Live || i < 0 || i >= Most) return 0;
        return Damage.Get(i);
    }

    public float ChangedAt(int i)
    {
        if (!Live || i < 0 || i >= Most) return -100f;
        return Changed.Get(i);
    }

    // Your strike (GillaOreVeins.Hit): counted here if this copy owns the ore, else sent to who does;
    // either way everyone else hears it.
    public void Hit(int node, int amount, Vector3 at, Vector3 normal)
    {
        if (!Live || node < 0 || node >= Places || amount <= 0) return;
        byte a = (byte)Mathf.Clamp(amount, 1, MostPerHit);
        if (Object.HasStateAuthority)
        {
            Count(node, a, Runner.LocalPlayer);
        }
        RPC_Hit((ushort)node, a, at, normal);
    }

    // A blast's harm, counted by the owner itself (no one sends it).
    public void HitAsOwner(int node, int amount, Vector3 at, Vector3 normal)
    {
        if (!Mine || node < 0 || node >= Places || amount <= 0) return;
        Count(node, Mathf.Max(1, amount), PlayerRef.None);
    }

    [Rpc(RpcSources.All, RpcTargets.All, InvokeLocal = false)]
    public void RPC_Hit(ushort node, byte amount, Vector3 at, Vector3 normal, RpcInfo info = default)
    {
        PlayerRef from = info.Source;
        if (node >= Places)
        {
            GillaNetGuard.Ignore(this, "a hit on no place", 3);
            return;
        }
        if (!GillaNetGuard.Spend(from, GillaNetGuard.Kind.Pick, HitsPerSecond, HitsAtOnce))
        {
            GillaNetGuard.Ignore(this, "too many hits", 3);
            return;
        }
        if (!GillaNetGuard.Near(from, at, HitReach, HitSlack))
        {
            GillaNetGuard.Ignore(this, "a hit from too far", 3);
            return;
        }
        GillaOreVeins veins = GillaOreVeins.Instance;
        if (veins != null) veins.Heard(node, at, normal);
        if (Object == null || !Object.HasStateAuthority) return;
        Count(node, (byte)Mathf.Min(amount, MostPerHit), from);
    }

    // The owner tells whoever's strike broke an ore: they drop what it leaves (they're down there, where
    // the cave's solid; the owner may be anywhere).
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Broke([RpcTarget] PlayerRef breaker, ushort node, byte kind, RpcInfo info = default)
    {
        if (node >= Places || kind == 0 || kind >= GillaOre.Kinds.Length) return;
        GillaOreVeins veins = GillaOreVeins.Instance;
        if (veins != null) veins.Drop((GillaOre.Kind)kind, node);
    }

    // The owner counts a hit: enough of them and it breaks, and what it leaves is dropped (by whoever broke
    // it, if they're still here; else here).
    private void Count(int node, int amount, PlayerRef by)
    {
        if (!Mine || node < 0 || node >= Places) return;
        byte kind = Kinds.Get(node);
        if (kind == 0 || amount == 0) return;
        GillaOreVeins veins = GillaOreVeins.Instance;
        int health = veins != null ? veins.HealthAt(node, (GillaOre.Kind)kind) : GillaOre.LookOf((GillaOre.Kind)kind).health;
        int d = Damage.Get(node) + amount;
        if (d >= health)
        {
            Kinds.Set(node, 0);
            Damage.Set(node, 0);
            Changed.Set(node, Stamp);
            if (!by.IsNone && by != Runner.LocalPlayer && InRoom(by))
            {
                RPC_Broke(by, (ushort)node, kind);
                return;
            }
            if (veins != null) veins.Drop((GillaOre.Kind)kind, node);
            return;
        }
        Damage.Set(node, (ushort)Mathf.Min(d, ushort.MaxValue));
    }

    private bool InRoom(PlayerRef p)
    {
        if (Runner == null) return false;
        foreach (PlayerRef q in Runner.ActivePlayers)
        {
            if (q == p) return true;
        }
        return false;
    }

    private void Put(int node, byte kind)
    {
        if (!Mine || node < 0 || node >= Places) return;
        Kinds.Set(node, kind);
        Damage.Set(node, 0);
        Changed.Set(node, Stamp);
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority)
        {
            hadAuthority = false;
            return;
        }
        // Two made at once (a master hand-over): the newest goes.
        GillaOreField first = Current;
        if (first != null && first != this && first.Live)
        {
            Runner.Despawn(Object);
            return;
        }
        GillaOreVeins veins = GillaOreVeins.Instance;
        if (veins == null || veins.rules == null) return;
        GillaOreVeins.Rule[] rules = veins.rules;
        float now = Now;
        if (!hadAuthority || ticks == null || ticks.Length != rules.Length)
        {
            hadAuthority = true;
            ticks = new float[rules.Length];
            for (int r = 0; r < rules.Length; r++)
            {
                ticks[r] = now + (rules[r] != null ? Mathf.Max(1f, rules[r].every) : 10f);
            }
        }
        if (!Filled)
        {
            for (int r = 0; r < rules.Length; r++)
            {
                if (rules[r] == null) continue;
                veins.Grow(rules[r], rules[r].most, i => i < Places ? Kinds.Get(i) : (byte)1, Put, true);
            }
            Filled = true;
            return;
        }
        for (int r = 0; r < rules.Length; r++)
        {
            GillaOreVeins.Rule rule = rules[r];
            if (rule == null || now < ticks[r]) continue;
            ticks[r] = now + Mathf.Max(1f, rule.every);
            veins.Grow(rule, rule.each, i => i < Places ? Kinds.Get(i) : (byte)1, Put, false);
        }
    }

    public void SetForTest(int node, GillaOre.Kind kind)
    {
        Put(node, (byte)kind);
    }

    // The room's master client makes the ore field if there's none (called every frame by GillaCaveSwitch,
    // wherever the master is).
    public static void Keep(NetworkObject prefab)
    {
        if (prefab == null) return;
        if (Current != null) return;
        if (Time.unscaledTime < nextTry) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        NetworkRunner runner = boot.Runner;
        if (runner == null || !runner.IsRunning || boot.Joining) return;
        if (!runner.IsSharedModeMasterClient) return;
        nextTry = Time.unscaledTime + TryEvery;
        try
        {
            runner.Spawn(prefab, Vector3.zero, Quaternion.identity, null, null, NetworkSpawnFlags.SharedModeStateAuthMasterClient);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[GillaOreField] couldn't make the ore field: " + e.Message);
        }
    }
}
