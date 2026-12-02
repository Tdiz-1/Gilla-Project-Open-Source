// Redux addition: the room-wide message for the boombox (carried: where it is now).
using Fusion;
using UnityEngine;

public partial class NetworkApe
{
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_BoomboxAt(Vector3 pos, Quaternion rot)
    {
        if (Object != null && Object.HasStateAuthority) return;   // the sender moved it already
        GillaBoomboxGrab grab = GillaBoomboxGrab.Instance;
        if (grab != null) grab.Remote(pos, rot);
    }
}
