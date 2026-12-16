// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Redux addition: the room-wide message for the boombox (carried: where it is now).
// Sent up to 15 times a second while it moves, so it goes unreliable: a lost one is simply replaced by
// the next (a reliable one held up every other reliable message behind it until it was resent). Unreliable
// messages still arrive in order. Where it comes to rest is sent a few times over (GillaBoomboxGrab).
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Rpc(RpcSources.StateAuthority, RpcTargets.All, Channel = RpcChannel.Unreliable)]
    public void RPC_BoomboxAt(Vector3 pos, Quaternion rot)
    {
        if (Object != null && Object.HasStateAuthority) return;   // the sender moved it already
        GillaBoomboxGrab grab = GillaBoomboxGrab.Instance;
        if (grab != null) grab.Remote(pos, rot);
    }
}
