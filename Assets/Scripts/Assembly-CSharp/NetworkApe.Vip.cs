// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// For the server panel (GillaServerPanel): whether this player owns the VIP bundle, as their own game
// says (NameTitles.OwnsVip: the bundle's pieces in their account, or its name tag), sent like their title
// and cosmetics are, so the round's state authority can tell who may hold the panel and give it to the
// first VIP in the room. Where the server publishes what accounts own (GillaOwned), GillaServerPanel.IsVip
// goes by that list instead of this.
using Fusion;

public partial class NetworkApe
{
    [Networked] private NetworkBool VipOwned { get; set; }

    // Whether this player says they own the VIP bundle.
    public bool SaysVip
    {
        get { return Live && (bool)VipOwned; }
    }

    // Yours, for the others: written only when it changes, and only by your own ape's state authority.
    public void ShowVip(bool vip)
    {
        if (!Live || Object == null || !Object.HasStateAuthority) return;
        if ((bool)VipOwned != vip) VipOwned = vip;
    }
}
