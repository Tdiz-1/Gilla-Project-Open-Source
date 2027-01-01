// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// The shipped build's GillaWornOff: something a body wore (a hat, glasses) knocked off it
// (GillaCorpse.KnockOff). It lies about as a thing of its own (its skinned parts baked where they were:
// baked) and goes with that body, or once it has fallen 40 m below where it came off (bornY).
using System.Collections.Generic;
using UnityEngine;

public class GillaWornOff : MonoBehaviour
{
    public GillaCorpse body;
    public readonly List<Mesh> baked = new List<Mesh>();
    private float bornY;

    private void Start()
    {
        bornY = transform.position.y;
    }

    private void Update()
    {
        if (body == null || transform.position.y < bornY - 40f)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        foreach (Mesh m in baked)
        {
            if (m != null)
            {
                Destroy(m);
            }
        }
    }
}
