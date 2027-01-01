// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL of GillaBoombox: Awake, InShopArea, ForgetShop).
// The shop's spaces (the boombox's Shop boxes) for everyone else: InShopArea says whether a point is in the shop
// (MonsterPlayer.InShop), known from the moment the boombox wakes, even while it's off or out of earshot.
using UnityEngine;

public partial class GillaBoombox : MonoBehaviour
{
    private static Bounds[] shopBoxes = new Bounds[0];

    private void Awake()
    {
        if (Application.isPlaying && shop != null && shop.Length != 0)
        {
            shopBoxes = shop;
        }
    }

    public static bool InShopArea(Vector3 p)
    {
        Bounds[] boxes = shopBoxes;
        for (int i = 0; i < boxes.Length; i++)
        {
            if (boxes[i].Contains(p))
            {
                return true;
            }
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetShop()
    {
        shopBoxes = new Bounds[0];
    }
}
