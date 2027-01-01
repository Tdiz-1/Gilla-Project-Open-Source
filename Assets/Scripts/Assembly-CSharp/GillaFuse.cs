// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt for the restored project from the shipped build's decompiled code (Cpp2IL ISIL).
// A fuse for the dig site's fuse box (Gilla_Item_Fuse: a GillaItem with this, no NetworkObject). Each
// player's are their own, made here only for them (GillaFuseBox), and go into the box's holders.
using UnityEngine;

public class GillaFuse : MonoBehaviour
{
    private GillaItem item;

    public GillaItem Item
    {
        get
        {
            if (item == null) item = GetComponent<GillaItem>();
            return item;
        }
    }
}
