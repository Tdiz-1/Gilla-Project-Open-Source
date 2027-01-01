// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// An owner-only thing (on a networked item): marks its item owner-only (GillaItem.OwnerOnly), so the owner
// menu's spawn buttons and grabbing go by MayHave: this headset has the owner role from the server
// (ModMenuAccess.RowRing).
// OPEN SOURCE: the build also reported, banned and hid owner things held or made by anyone else; that
// policing is gone.
using Fusion;
using UnityEngine;

public class GillaOwnerOnly : NetworkBehaviour
{
    public GillaItem item;

    // This headset may have owner things: the server says it's the owner.
    public static bool MayHave
    {
        get { return ModMenuAccess.RowRing; }
    }

    private void Awake()
    {
        if (item == null)
        {
            item = GetComponent<GillaItem>();
        }
        if (item != null)
        {
            item.OwnerOnly = true;
        }
    }
}
