// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP / ISIL).
// A mesh's bounds in its own object's space, also for a static-batched one: there the mesh filter's
// mesh is the whole batch, so its bounds are taken from the renderer's world bounds instead, brought
// back into the object's space corner by corner.
using UnityEngine;

public static class GillaOwnBounds
{
    public static Bounds Of(MeshFilter mf)
    {
        if (mf == null) return default(Bounds);
        Renderer r = mf.GetComponent<Renderer>();
        if (r != null && r.isPartOfStaticBatch)
        {
            Bounds world = r.bounds;
            Transform t = mf.transform;
            Vector3 lo = world.min, hi = world.max;
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) != 0 ? hi.x : lo.x, (i & 2) != 0 ? hi.y : lo.y, (i & 4) != 0 ? hi.z : lo.z);
                Vector3 p = t.InverseTransformPoint(corner);
                if (i == 0)
                {
                    min = p;
                    max = p;
                }
                else
                {
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
            }
            Bounds b = new Bounds();
            b.SetMinMax(min, max);
            return b;
        }
        if (mf.sharedMesh != null) return mf.sharedMesh.bounds;
        return default(Bounds);
    }
}
