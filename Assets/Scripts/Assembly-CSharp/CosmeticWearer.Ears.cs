// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's tucked ears (CosmeticWearer.EarsTucked / TuckEars / Tucked / KeepEars, fields earsTucked,
// EarZone, EarRoot, EarKeep, tuckedOf, untuckedOf; CosmeticCatalog.Entry.tucksEars: "worn, the ape's ears are
// tucked flat under it (a hat that comes down over them: the bucket hat)").
// While such a hat is worn, the head's mesh is swapped for a copy with its ears folded in, made once per head
// mesh and shared. The fold is the shipped one, measured off the build's own baked copy
// (Mesh/BuddyApe_Head_EarsTucked against Mesh/BuddyApe_Head): every vertex out past |x| = 0.077 (the ears) is
// pulled in to 1/4 of its reach past there sideways, 0.6 of its height about y = -0.025 and 0.7 of its depth
// about z = 0.36, blended in (smoothstep) over its first 0.006 past the edge; normals, UVs, weights and blend
// shapes stay as they are.
using System.Collections.Generic;
using UnityEngine;

public partial class CosmeticWearer
{
    // Where the ears are, in the head mesh's space: from |x| = EarZone.x out, blended in over EarZone.y,
    // between heights EarZone.z and EarZone.w.
    private static readonly Vector4 EarZone = new Vector4(0.077f, 0.006f, -0.07f, 0.03f);
    // What they're folded towards (x mirrored to the ear's side) ...
    private static readonly Vector3 EarRoot = new Vector3(0.077f, -0.025f, 0.36f);
    // ... and how much of their reach from there they keep.
    private static readonly Vector3 EarKeep = new Vector3(0.25f, 0.6f, 0.7f);
    private static readonly Dictionary<Mesh, Mesh> tuckedOf = new Dictionary<Mesh, Mesh>();
    private static readonly Dictionary<Mesh, Mesh> untuckedOf = new Dictionary<Mesh, Mesh>();
    private bool earsTucked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetEars()
    {
        tuckedOf.Clear();
        untuckedOf.Clear();
    }

    // The head mesh with its ears tucked flat (made once a head mesh); the head itself if it can't be read.
    public static Mesh EarsTucked(Mesh head)
    {
        if (head == null) return null;
        if (Tucked(head)) return head;
        Mesh made;
        if (tuckedOf.TryGetValue(head, out made) && made != null) return made;
        if (!head.isReadable) return head;
        made = Object.Instantiate(head);
        made.name = head.name + "_EarsTucked";
        made.hideFlags = HideFlags.DontSave;
        Vector3[] v = made.vertices;
        // Heads made at another size than the ape's own: its ears' reach (BuddyApe_Head: 0.0976) says how much.
        float scale = 1f;
        float half = head.bounds.extents.x;
        if (half > 0.0001f) scale = half / 0.097628974f;
        if (scale < 0.25f || scale > 4f) scale = 1f;
        TuckEars(v, scale);
        made.vertices = v;
        made.RecalculateBounds();
        tuckedOf[head] = made;
        untuckedOf[made] = head;
        return made;
    }

    // Folds the ears in, in place (positions in the head mesh's space, at this size against the ape's).
    public static void TuckEars(Vector3[] v, float scale)
    {
        if (v == null) return;
        float from = EarZone.x * scale;
        float blend = Mathf.Max(EarZone.y * scale, 1e-6f);
        float low = EarZone.z * scale;
        float high = EarZone.w * scale;
        Vector3 root = EarRoot * scale;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = v[i];
            float ax = Mathf.Abs(p.x);
            if (ax <= from || p.y < low || p.y > high) continue;
            float t = Mathf.Clamp01((ax - from) / blend);
            float w = t * t * (3f - 2f * t);
            float side = p.x < 0f ? -1f : 1f;
            Vector3 folded = new Vector3(
                side * (root.x + EarKeep.x * (ax - root.x)),
                root.y + EarKeep.y * (p.y - root.y),
                root.z + EarKeep.z * (p.z - root.z));
            v[i] = Vector3.LerpUnclamped(p, folded, w);
        }
    }

    // A head mesh with its ears already tucked (ours, or one baked like that in the build's scenes).
    private static bool Tucked(Mesh head)
    {
        if (head == null) return false;
        return untuckedOf.ContainsKey(head) || head.name.EndsWith("_EarsTucked");
    }

    // The head's ears tucked while something worn wants them so, out again when it's off. Checked every
    // frame (cheap): a skin or the tearing may put the head's own mesh back.
    private void KeepEars()
    {
        SkinnedMeshRenderer head = eyes;
        if (head == null || head.sharedMesh == null) return;
        bool want = false;
        for (int i = 0; i < ids.Length && !want; i++)
        {
            CosmeticCatalog.Entry e = CosmeticCatalog.Of(ids[i]);
            if (e != null && e.tucksEars) want = true;
        }
        Mesh mesh = head.sharedMesh;
        bool tucked = Tucked(mesh);
        if (want && !tucked)
        {
            Mesh folded = EarsTucked(mesh);
            if (folded != null && folded != mesh) head.sharedMesh = folded;
        }
        else if (!want && tucked)
        {
            Mesh back;
            if (untuckedOf.TryGetValue(mesh, out back) && back != null) head.sharedMesh = back;
        }
        earsTucked = Tucked(head.sharedMesh);
    }
}
