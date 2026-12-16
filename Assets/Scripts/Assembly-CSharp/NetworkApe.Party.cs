// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Party messages (GillaParty): sent from your own ape to one player in the room.
using Fusion;

public partial class NetworkApe
{
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RPC_Party([RpcTarget] PlayerRef target, byte kind, string a, string b, int n, RpcInfo info = default)
    {
        // only the ape's owner speaks for it, and not too often
        if (Object == null || info.Source != Object.StateAuthority) return;
        if (!GillaNetGuard.Spend(info.Source, GillaNetGuard.Kind.Party, 1f, 8f))
        {
            GillaNetGuard.Ignore(this, "party message", 3);
            return;
        }
        if ((a != null && a.Length > 256) || (b != null && b.Length > 256)) return;
        GillaParty.Got(this, kind, a ?? "", b ?? "", n);
    }
}
