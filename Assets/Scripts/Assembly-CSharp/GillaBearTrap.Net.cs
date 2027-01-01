// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// GillaBearTrap's network side: Spawned (one shut before you came is shown shut) and the springing RPC
// (a position that isn't a real number is dropped).
using Fusion;
using UnityEngine;

public partial class GillaBearTrap
{
    public override void Spawned()
    {
        shown = State;
        if (State == IsSprung)
        {
            sprung = true;
            sprungAtHere = Time.time;
            Pose(1f);
            PoseDog(1f);
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RPC_Sprung(Vector3 at, NetworkBool flesh, RpcInfo info = default)
    {
        if (!info.IsInvokeLocal)
        {
            if (!isActiveAndEnabled) return;
            if (!float.IsFinite(at.x) || !float.IsFinite(at.y) || !float.IsFinite(at.z)) return;
        }
        Sprung(at, flesh);
    }
}
