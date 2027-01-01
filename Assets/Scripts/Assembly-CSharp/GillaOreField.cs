// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the shipped build (cpp2il ISIL / ARM64). The cave's ore on the network
// (Gilla_OreField.prefab): for each of the veins' places, one packed int — its kind (4 bits), the damage
// counted on it (12 bits) and when it last changed (16 bits, quarter seconds of the room's time). The room's
// master client makes it (Keep, from GillaCaveSwitch) and owns it: it grows the ore by the veins' rules and
// counts the hits players send (RPC_Hit; an ore that needs a harder hit ignores a softer one). Everyone shows it
// through GillaOreVeins.
using System;
using Fusion;
using UnityEngine;

public class GillaOreField : NetworkBehaviour
{
    private static readonly GillaRoomMaster.Single<GillaOreField> fields = new GillaRoomMaster.Single<GillaOreField>();
    private static float nextTry;
    private float[] ticks;
    private bool hadAuthority;

    [Networked, Capacity(640)]
    private NetworkArray<int> Places { get; }

    [Networked]
    private NetworkBool Filled { get; set; }

    public static GillaOreField Current
    {
        get { return fields.Current; }
    }

    public bool Live
    {
        get { return Object != null && Object.Runner && Object.Runner.Exists(Object); }
    }

    public float Now
    {
        get { return Live ? Runner.SimulationTime : 0f; }
    }

    public override void Spawned()
    {
        fields.Add(this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        fields.Remove(this);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        fields.Clear();
    }

    public byte KindAt(int i)
    {
        if (!Live || (uint)i > 639u) return 0;
        return (byte)(Places[i] & 0xF);
    }

    public int DamageAt(int i)
    {
        if (!Live || (uint)i > 639u) return 0;
        return (Places[i] >> 4) & 0xFFF;
    }

    // When a place last changed (the room's time), or 0 if it never has.
    public float ChangedAt(int i)
    {
        if (!Live || (uint)i > 639u) return 0f;
        int v = Places[i];
        if ((uint)v < 0x10000u) return 0f;
        float now = Runner.SimulationTime;
        int age = ((int)(now * 4f) - (int)((uint)v >> 16)) & 0xFFFF;
        return Mathf.Max(0.001f, now - age * 0.25f);
    }

    public int StampAt(int i)
    {
        if (!Live || (uint)i > 639u) return 0;
        return (int)((uint)Places[i] >> 16);
    }

    // Whether a place changed within before seconds ago (or up to ahead seconds on).
    public bool ChangedWithin(int i, float before, float ahead)
    {
        int stamp = StampAt(i);
        if (stamp == 0) return false;
        return StampNear((int)(Runner.SimulationTime * 4f), stamp, before, ahead);
    }

    public static bool StampNear(int now, int stamp, float before, float ahead)
    {
        float d = (short)(now - stamp);
        return ahead * -4f <= d && d <= before * 4f;
    }

    private static int Pack(int kind, int damage, int stamp)
    {
        return kind | (Mathf.Clamp(damage, 0, 0xFFF) << 4) | (stamp << 16);
    }

    // Your strike (GillaOreVeins.Hit): counted here if this copy owns the ore, and sent to everyone else.
    public void Hit(int node, int amount, Vector3 at, Vector3 normal)
    {
        if ((uint)node > 639u) return;
        byte a = (byte)Mathf.Clamp(amount, 0, 255);
        if (HasStateAuthority) Count(node, a);
        RPC_Hit((ushort)node, a, at, normal);
    }

    [Rpc(RpcSources.All, RpcTargets.All, InvokeLocal = false)]
    public void RPC_Hit(ushort node, byte amount, Vector3 at, Vector3 normal, RpcInfo info = default)
    {
        GillaOreVeins veins = GillaOreVeins.Instance;
        if (veins == null) return;
        if (this != Current) return;
        int i = node;
        if (i > 639 || i >= veins.nodes.Length) return;
        if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
        if (!float.IsFinite(normal.x) || !float.IsFinite(normal.y) || !float.IsFinite(normal.z)) return;
        int kind = KindAt(i);
        if (kind != 0 && kind < GillaOre.Kinds.Length)
        {
            int minHit = GillaOre.Kinds[kind].minHit;
            if (minHit >= 1 && minHit > amount) return;
        }
        veins.Heard(i, at, normal);
        if (Object == null || !Object.HasStateAuthority) return;
        Count(i, amount);
    }

    // The owner counts a hit: enough and it breaks, and drops what it leaves (here).
    private void Count(int node, byte amount)
    {
        int v = Places[node];
        int kind = v & 0xF;
        if (kind == 0 || kind >= GillaOre.Kinds.Length) return;
        GillaOreVeins veins = GillaOreVeins.Instance;
        int health = veins != null ? veins.HealthAt(node, (GillaOre.Kind)kind) : GillaOre.Kinds[kind].health;
        int d = ((v >> 4) & 0xFFF) + amount;
        if (d >= health)
        {
            Places.Set(node, Stamp << 16);
            if (veins != null) veins.Drop((GillaOre.Kind)kind, node);
            return;
        }
        Places.Set(node, (int)((uint)v & 0xFFFF000Fu) | (Mathf.Min(d, 0xFFF) << 4));
    }

    // Now, in quarter seconds (never 0: 0 is "never changed").
    private int Stamp
    {
        get
        {
            int s = (int)(Runner.SimulationTime * 4f) & 0xFFFF;
            return s > 1 ? s : 1;
        }
    }

    private void Put(int node, byte kind)
    {
        Places.Set(node, Pack(kind & 0xF, 0, Stamp));
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority)
        {
            hadAuthority = false;
            return;
        }
        GillaOreVeins veins = GillaOreVeins.Instance;
        if (veins == null) return;
        float now = Runner.SimulationTime;
        if (!hadAuthority || ticks == null || ticks.Length != veins.rules.Length)
        {
            hadAuthority = true;
            ticks = new float[veins.rules.Length];
            for (int r = 0; r < ticks.Length; r++) ticks[r] = now + veins.rules[r].every;
        }
        if (Filled)
        {
            for (int r = 0; r < ticks.Length; r++)
            {
                if (now < ticks[r]) continue;
                GillaOreVeins.Rule rule = veins.rules[r];
                ticks[r] = now + rule.every;
                veins.Grow(rule, rule.each, i => (byte)(Places[i] & 0xF), Put, false);
            }
            return;
        }
        Filled = true;
        GillaOreVeins.Rule[] rules = veins.rules;
        for (int r = 0; r < rules.Length; r++)
        {
            GillaOreVeins.Rule rule = rules[r];
            veins.Grow(rule, rule.most, i => (byte)(Places[i] & 0xF), Put, true);
        }
    }

    // The room's master client makes the ore field if there's none (called every frame by GillaCaveSwitch).
    public static void Keep(NetworkObject prefab)
    {
        if (prefab == null) return;
        GillaOreField cur = Current;
        if (cur != null && cur.Live) return;
        if (Time.unscaledTime < nextTry) return;
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot == null) return;
        NetworkRunner runner = boot.Runner;
        if (runner == null || !runner.IsRunning) return;
        // The build's PadPalm and ArcGrain (its obfuscated names for Joining and Kind).
        if (boot.Joining) return;
        if (boot.Kind != NetworkBootstrap.Lobby.Regular) return;
        if (!runner.IsSharedModeMasterClient) return;
        nextTry = Time.unscaledTime + 3f;
        try
        {
            runner.Spawn(prefab, Vector3.zero, Quaternion.identity, null, null, NetworkSpawnFlags.SharedModeStateAuthMasterClient);
            // RECOVERY: unsure — the build reads a string off the runner here (taken as the room's name).
            Debug.Log("[GillaOreField] made the ore's field in '" + (runner.SessionInfo != null ? runner.SessionInfo.Name : "") + "', as its master client");
        }
        catch (Exception e)
        {
            // RECOVERY: unsure — the closing text of this message isn't recovered (taken as ")").
            Debug.LogError("[GillaOreField] couldn't make the ore's field (" + e.Message + ")");
        }
    }

    // RECOVERY: kept for project callers (not in build) — GillaMonsterKillTest puts an ore on a place.
    public void SetForTest(int node, GillaOre.Kind kind)
    {
        if (Object == null || !Object.HasStateAuthority || (uint)node > 639u) return;
        Put(node, (byte)kind);
    }

    // RECOVERY: kept for project callers (not in build) — whether this copy owns the ore.
    public bool Mine
    {
        get { return Live && Object.HasStateAuthority; }
    }
}
