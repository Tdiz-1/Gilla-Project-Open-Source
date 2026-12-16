// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// The shop's spaces (the boombox's Shop boxes) for everyone else: InShopArea says whether a point is in
// the shop (no shoving in the shop: NetworkApe.ShoveInShop; and whatever else keeps the shop calm),
// known from the moment the boombox wakes, even while it's switched off or out of earshot.
using System.Collections.Generic;
using UnityEngine;

public partial class GillaBoombox : MonoBehaviour
{
    private static Bounds[] shopBoxes = new Bounds[0];

    private void Awake()
    {
        if (shop == null || shop.Length == 0) return;
        List<Bounds> all = new List<Bounds>(shopBoxes);
        for (int i = 0; i < shop.Length; i++)
        {
            if (!all.Contains(shop[i]))
            {
                all.Add(shop[i]);
            }
        }
        shopBoxes = all.ToArray();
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
