// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's torn pieces bleed: whoever tears or cuts a piece off tells it where it came off
// (BleedsFrom, the cut end, world), and for a while drops fall from there (GillaSplatter.Drip: seen
// falling, and a drop where each lands), fewer and smaller as it bleeds out. All: the pieces about now.
using System.Collections.Generic;
using UnityEngine;

public partial class TornPiece
{
    private const float BleedsFor = 9f;       // seconds a piece drips after it's come off
    private const float FirstEvery = 0.18f;   // between drops, at first
    private const float LastEvery = 1.4f;     // between drops, at the end
    public static readonly List<TornPiece> All = new List<TornPiece>();
    private Vector3 bleedsAt;
    private float bledFrom;
    private float nextDrip;

    // It bleeds from there (world: the end it came off at), starting now.
    public void BleedsFrom(Vector3 at)
    {
        if (float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z))
        {
            return;
        }
        bleedsAt = transform.InverseTransformPoint(at);
        bledFrom = Time.time;
        nextDrip = Time.time + Random.Range(0.05f, 0.25f);
    }

    private void OnEnable()
    {
        if (!All.Contains(this))
        {
            All.Add(this);
        }
        // counted in the gore budget from now (its age, how many lie about, its physics)
        cameAt = Time.time;
        GillaGoreBudget.Came(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    private void Drip()
    {
        float since = Time.time - bledFrom;
        if (since > BleedsFor)
        {
            bledFrom = 0f;
            return;
        }
        float k = since / BleedsFor;
        nextDrip = Time.time + Mathf.Lerp(FirstEvery, LastEvery, k) * Random.Range(0.7f, 1.3f);
        Vector3 at = transform.TransformPoint(bleedsAt);
        // the drop falls from the low side of the cut end
        at += Vector3.down * 0.01f;
        float size = Mathf.Lerp(0.05f, 0.02f, k) * Mathf.Clamp(transform.lossyScale.y, 0.5f, 2f);
        GillaSplatter.Drip(at, size);
    }
}
