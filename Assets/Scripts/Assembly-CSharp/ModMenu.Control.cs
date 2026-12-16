// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The owner menu's CONTROL page (owners and admins only, as the rest of the admin pages): the BE THE
// MONSTER server panel (GillaServerPanel), only in a BE THE MONSTER room.
//  - ENABLE SERVER PANEL: the panel shows for you (nobody else) even in a public room, and you may use it
//    without the VIP bundle.
//  - TAKE CONTROL: the panel's yours, whoever had it (they lose it). The round's state authority checks
//    you're staff before it gives it you.
using UnityEngine;

public partial class ModMenu
{
    // Whether you're in a BE THE MONSTER room (false, and said, when not).
    private bool InMonsterRoom()
    {
        NetworkBootstrap boot = NetworkBootstrap.Instance;
        if (boot != null && !boot.Joining && boot.Kind == NetworkBootstrap.Lobby.Monster && boot.Runner != null && boot.Runner.IsRunning)
        {
            return true;
        }
        Toast("ONLY IN A BE THE MONSTER ROOM");
        return false;
    }

    private void ControlPage()
    {
        Page p = AddPage("CONTROL");
        Action(p, "ENABLE SERVER PANEL", () =>
        {
            if (!AdminOnly() || !InMonsterRoom()) return;
            GillaServerPanel.OwnerShown = !GillaServerPanel.OwnerShown;
            Toast(GillaServerPanel.OwnerShown ? "SERVER PANEL ON (JUST FOR YOU)" : "SERVER PANEL OFF");
        }, () => GillaServerPanel.OwnerShown ? "ON" : "OFF");
        Action(p, "TAKE CONTROL", () =>
        {
            if (!AdminOnly() || !InMonsterRoom()) return;
            Toast(GillaServerPanel.ForceTake());
        }, null);
    }
}
