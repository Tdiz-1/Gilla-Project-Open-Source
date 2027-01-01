// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// GillaDynamite's network side: Spawned (a stick carried in someone's backpack keeps its burn time), and the
// bang RPC, looked at first (WentOffThere) when another headset sent it.
using Fusion;
using UnityEngine;

public partial class GillaDynamite
{
    public override void Spawned()
    {
        if (Object != null && Object.HasStateAuthority) return;
        if (!Lit) return;
        PlayerRef by = Object != null && Object.IsValid ? Object.StateAuthority : PlayerRef.None;
        if (GillaBackpack.CarriedBy(by))
        {
            litSince = Time.time - Burn * fuseSeconds;
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_GoOff(Vector3 at, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal && !isActiveAndEnabled) return;
        if (!info.IsInvokeLocal && !WentOffThere(at, info.Source)) return;
        GoOff(at);
    }

    // Whether a bang at `at`, from that player, goes off here: a real place, and not in the spawn room
    // (unless the owner set it off).
    private bool WentOffThere(Vector3 at, PlayerRef from)
    {
        if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return false;
        if (KeptOut(at, from)) return false;
        if (KeptOut(Where, from)) return false;
        return true;
    }
}
