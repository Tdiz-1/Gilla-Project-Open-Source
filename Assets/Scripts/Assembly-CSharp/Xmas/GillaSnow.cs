// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build.
// Christmas update: a pile, cap or drift of snow you can scoop snowballs from (GillaSnowballs asks Near).
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GillaSnow : MonoBehaviour
{
    private static readonly List<GillaSnow> all = new List<GillaSnow>();
    private static readonly Collider[] touching = new Collider[64];

    private Collider[] colliders = new Collider[0];
    private Renderer[] renderers = new Renderer[0];

    private void OnEnable()
    {
        colliders = GetComponentsInChildren<Collider>();
        renderers = GetComponentsInChildren<Renderer>();
        all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // Is there snow within `margin` of `at`? (a hand scooping)
    public static bool Near(Vector3 at, float margin)
    {
        if (all.Count == 0) return false;
        int n = Physics.OverlapSphereNonAlloc(at, margin, touching, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            if (touching[i] != null && touching[i].GetComponentInParent<GillaSnow>() != null) return true;
        }
        foreach (GillaSnow snow in all)
        {
            if (snow == null || snow.colliders == null) continue;
            if (snow.colliders.Length > 0)
            {
                for (int c = 0; c < snow.colliders.Length; c++)
                {
                    Collider col = snow.colliders[c];
                    if (col != null && col.enabled && Inside(col, at, margin)) return true;
                }
                continue;
            }
            // Snow without colliders (dressing only): its renderers' boxes will do.
            if (snow.renderers == null) continue;
            for (int r = 0; r < snow.renderers.Length; r++)
            {
                Renderer rend = snow.renderers[r];
                if (rend == null) continue;
                Bounds b = rend.bounds;
                b.Expand(margin + margin);
                if (b.Contains(at)) return true;
            }
        }
        return false;
    }

    // Within the collider's box (plus margin), and no higher than its top surface right above/below the point.
    private static bool Inside(Collider c, Vector3 at, float margin)
    {
        Bounds b = c.bounds;
        Vector3 min = b.min;
        Vector3 max = b.max;
        if (at.x < min.x - margin || at.x > max.x + margin) return false;
        if (at.z < min.z - margin || at.z > max.z + margin) return false;
        if (at.y < min.y - margin || at.y > max.y + margin) return false;
        float top = max.y + 0.05f;
        Ray down = new Ray(new Vector3(at.x, top, at.z), Vector3.down);
        if (!c.Raycast(down, out RaycastHit hit, top - min.y + margin)) return false;
        return at.y <= hit.point.y + margin;
    }
}
