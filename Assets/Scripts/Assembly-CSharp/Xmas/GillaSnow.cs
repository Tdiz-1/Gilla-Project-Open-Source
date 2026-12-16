// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Christmas update: a pile, cap or drift of snow you can scoop snowballs from (GillaSnowballs asks Near).
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GillaSnow : MonoBehaviour
{
    private static readonly List<GillaSnow> all = new List<GillaSnow>();
    private static readonly HashSet<Collider> snowy = new HashSet<Collider>();
    private static readonly Collider[] touching = new Collider[16];

    private Collider[] colliders;
    private Renderer[] renderers;

    public static IReadOnlyList<GillaSnow> All => all;

    private void OnEnable()
    {
        if (colliders == null) colliders = GetComponentsInChildren<Collider>(true);
        if (renderers == null) renderers = GetComponentsInChildren<Renderer>(true);
        all.Add(this);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null) snowy.Add(colliders[i]);
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (colliders == null) return;
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null) snowy.Remove(colliders[i]);
        }
    }

    // Is there snow within `margin` of `at`? (a hand scooping, a foot landing)
    public static bool Near(Vector3 at, float margin)
    {
        if (all.Count == 0) return false;
        int n = Physics.OverlapSphereNonAlloc(at, Mathf.Max(0.005f, margin), touching, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (touching[i] != null && snowy.Contains(touching[i])) return true;
        }
        // Snow without colliders (dressing only): its renderer's box will do.
        for (int s = 0; s < all.Count; s++)
        {
            GillaSnow snow = all[s];
            if (snow == null || snow.colliders.Length > 0) continue;
            for (int r = 0; r < snow.renderers.Length; r++)
            {
                Renderer rend = snow.renderers[r];
                if (rend != null && rend.enabled && Inside(rend.bounds, at, margin)) return true;
            }
        }
        return false;
    }

    private static bool Inside(Bounds b, Vector3 at, float margin)
    {
        b.Expand(margin * 2f);
        return b.Contains(at);
    }

    private static bool Inside(Collider c, Vector3 at, float margin)
    {
        return c != null && c.enabled && Inside(c.bounds, at, margin);
    }
}
