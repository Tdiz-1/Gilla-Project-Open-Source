// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaShardSet: the shards of one shatter (GillaShatter) share their materials,
// copies the set owns (the fur's texture too, held from GillaShatter's copies). It goes when the last of
// its shards has.
using System.Collections.Generic;
using UnityEngine;

public class GillaShardSet : MonoBehaviour
{
    [System.NonSerialized]
    public List<Material> own = new List<Material>();
    [System.NonSerialized]
    public List<Texture2D> furs = new List<Texture2D>();
    [System.NonSerialized]
    public int alive;

    // One of its shards has gone.
    public void Gone()
    {
        alive--;
        if (alive <= 0 && this != null)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < own.Count; i++)
        {
            if (own[i] != null)
            {
                Destroy(own[i]);
            }
        }
        for (int i = 0; i < furs.Count; i++)
        {
            GillaShatter.Release(furs[i]);
        }
    }
}
