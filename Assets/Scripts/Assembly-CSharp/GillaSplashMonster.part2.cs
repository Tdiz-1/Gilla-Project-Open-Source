// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / Cpp2IL ISIL and ARM64). Logic follows the shipped code.
// The networked half: splashes and catches sent around, and the state sent from the authority.
using Fusion;
using UnityEngine;

public partial class GillaSplashMonster : NetworkBehaviour
{
    // The game spawned it for this pool.
    public void MadeFor(byte index)
    {
        NetPool = index;
    }

    public void Splash(Vector3 at, float strength, bool loud)
    {
        if (Live)
        {
            RPC_Splash(at, strength, loud);
            return;
        }
        Splashed(at, strength, loud, PlayerRef.None);
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    private void RPC_Splash(Vector3 at, float strength, NetworkBool loud, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
            if (float.IsNaN(strength) || float.IsInfinity(strength)) return;
            strength = Mathf.Clamp01(strength);
        }
        Splashed(at, strength, loud, info.Source);
    }

    private void Splashed(Vector3 at, float strength, bool loud, PlayerRef from)
    {
        GillaSplashDirector.Show(at, strength, loud);
        if (Authority)
        {
            Heard(at, from, loud);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Caught(RpcInfo info = default)
    {
        if (state == Kill) return;
        StartKill(info.Source);
    }

    public override void Spawned()
    {
        seenKills = NetKills;
        if (Object.HasStateAuthority)
        {
            poolIndex = NetPool;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.HasStateAuthority) return;
        NetState = state;
        NetSpeed = animSpeed;
        NetPace = pace;
        NetSink = sink;
        NetLook = look;
        NetLookWeight = lookWeight;
        NetKills = kills;
        NetVictim = victim;
    }

    public override void Render()
    {
        if (Object != null && Object.HasStateAuthority) return;
        if (NetState == Hear && state != Hear)
        {
            Screech();
        }
        state = NetState;
        animSpeed = NetSpeed;
        pace = NetPace;
        sink = NetSink;
        look = NetLook;
        lookWeight = NetLookWeight;
        poolIndex = NetPool;
        if (NetKills == seenKills) return;
        seenKills = NetKills;
        // the one it has saw it through their own kill cam already
        if (NetVictim == Runner.LocalPlayer) return;
        brain.PlayKill();
    }
}
