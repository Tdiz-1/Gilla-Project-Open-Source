// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (not the original source).
// CosmeticWearer's tucked ears: while a hat that tucks them is worn (CosmeticCatalog.Entry.tucksEars), the
// head's mesh is swapped for a copy with its ears folded in (made once per head mesh and shared), and back
// when it comes off.
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer
{
    // Where the ears are, in the head mesh's space: out past |x| = EarZone.x, above y = EarZone.y, between
    // depths EarZone.z and EarZone.w.
    private static readonly Vector4 EarZone = new Vector4(0.077f, -0.065f, 0.315f, 0.405f);
    // What they're folded towards (x on the ear's side) ...
    private static readonly Vector3 EarRoot = new Vector3(0.077f, -0.025f, 0.36f);
    // ... and how much of their reach from there they keep.
    private static readonly Vector3 EarKeep = new Vector3(0.25f, 0.6f, 0.7f);
    private static readonly Dictionary<Mesh, Mesh> tuckedOf = new Dictionary<Mesh, Mesh>();
    private static readonly Dictionary<Mesh, Mesh> untuckedOf = new Dictionary<Mesh, Mesh>();

    // The head mesh with its ears tucked flat; the head itself if they already are or it can't be read.
    public static Mesh EarsTucked(Mesh head)
    {
        if (head == null || Tucked(head) || !head.isReadable)
        {
            return head;
        }
        if (tuckedOf.TryGetValue(head, out Mesh made) && made != null)
        {
            return made;
        }
        made = Object.Instantiate(head);
        made.name = head.name + " (ears tucked)";
        made.hideFlags = HideFlags.DontSave;
        Vector3[] v = made.vertices;
        TuckEars(v, 1f);
        made.vertices = v;
        made.RecalculateBounds();
        tuckedOf[head] = made;
        untuckedOf[made] = head;
        return made;
    }

    // Folds the ears in, in place (positions in the head mesh's space, at this scale), blended in over the
    // first 0.006 past the ear's edge.
    public static void TuckEars(Vector3[] v, float scale)
    {
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = v[i] / scale;
            float ax = Mathf.Abs(p.x);
            if (ax <= EarZone.x || p.y <= EarZone.y || p.z <= EarZone.z || p.z >= EarZone.w)
            {
                continue;
            }
            float t = Mathf.Clamp01((ax - EarZone.x) / 0.006f);
            float k = Mathf.Clamp01(t * t * (3f - 2f * t));
            Vector3 root = new Vector3(p.x < 0f ? -EarRoot.x : EarRoot.x, EarRoot.y, EarRoot.z);
            Vector3 folded = root + Vector3.Scale(p - root, EarKeep);
            v[i] = (p + (folded - p) * k) * scale;
        }
    }

    // A head mesh with its ears already tucked: nothing out past the ears' reach.
    private static bool Tucked(Mesh head)
    {
        Bounds b = head.bounds;
        return Mathf.Max(b.max.x, -b.min.x) < 0.09f;
    }

    // The head's ears tucked while something worn wants them so (earsTucked), out again when it's off.
    private void KeepEars()
    {
        Dismemberment.Part part = body != null ? body.Find(ApePart.Head) : null;
        SkinnedMeshRenderer head = part != null ? part.renderer : null;
        if (head == null || head.sharedMesh == null)
        {
            return;
        }
        bool tucked = Tucked(head.sharedMesh);
        if (earsTucked && !tucked)
        {
            if (Application.isPlaying)
            {
                head.sharedMesh = EarsTucked(head.sharedMesh);
            }
            return;
        }
        if (!earsTucked && tucked && untuckedOf.TryGetValue(head.sharedMesh, out Mesh whole))
        {
            head.sharedMesh = whole;
        }
    }
}
