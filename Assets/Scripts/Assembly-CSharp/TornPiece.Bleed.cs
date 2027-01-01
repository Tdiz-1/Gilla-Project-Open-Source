// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
// Rebuilt from the decompiled build (round 3): every method body follows the build's code.
// A piece drips blood from where it came off for 30 seconds, the drops smaller and further apart.
using System.Collections.Generic;
using UnityEngine;

public partial class TornPiece
{
    public static readonly List<TornPiece> All = new List<TornPiece>();
    private Vector3 bleedsAt;
    private float bledFrom = -1f;
    private float nextDrip;

    public void BleedsFrom(Vector3 at)
    {
        bleedsAt = transform.InverseTransformPoint(at);
        bledFrom = Time.time;
        nextDrip = Time.time + Random.Range(0.2f, 0.5f);
    }

    private void Drip()
    {
        float k = (Time.time - bledFrom) / 30f;
        if (k >= 1f)
        {
            bledFrom = -1f;
            return;
        }
        Vector3 at = transform.TransformPoint(bleedsAt);
        GillaSplatter.Drip(at, Mathf.Lerp(0.13f, 0.09f, k) * Random.Range(0.85f, 1.15f));
        nextDrip = Time.time + (0.35f + 1.85f * k) * Random.Range(0.8f, 1.25f);
    }
}
