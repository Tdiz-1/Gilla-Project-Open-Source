// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// A gore piece whose verts lean (uv4.x) toward a second bone: the shader blends them with _OtherBone. Freeze bakes the
// blend into a mesh of its own (for when the other bone is going away); Settle freezes every bend under a gore piece
// whose other bone isn't kept.
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(1000)]
public class GillaWoundBend : MonoBehaviour
{
    private static readonly int OtherBone = Shader.PropertyToID("_OtherBone");

    private static readonly int Bends = Shader.PropertyToID("_Bends");

    private static readonly List<Vector3> points = new List<Vector3>();

    private static readonly List<Vector2> bends = new List<Vector2>();

    public Transform other;

    public Matrix4x4 bind;

    private Renderer shown;

    private MaterialPropertyBlock block;

    private Mesh own;

    private void LateUpdate()
    {
        Bend();
    }

    private void OnDestroy()
    {
        if (own != null)
        {
            Object.Destroy(own);
        }
    }

    public void Bend()
    {
        if (shown == null)
        {
            shown = GetComponent<Renderer>();
        }
        if (shown == null)
        {
            return;
        }
        if (block == null)
        {
            block = new MaterialPropertyBlock();
        }
        Matrix4x4 m = other != null ? other.localToWorldMatrix * bind : transform.localToWorldMatrix;
        block.SetMatrix(OtherBone, m);
        block.SetFloat(Bends, 1f);
        shown.SetPropertyBlock(block);
    }

    // Bakes the lean toward the other bone into a mesh of its own, and lets the other bone go.
    public void Freeze()
    {
        MeshFilter filter = GetComponent<MeshFilter>();
        if (filter == null)
        {
            return;
        }
        Mesh mesh = filter.sharedMesh;
        if (other == null)
        {
            return;
        }
        if (mesh == null || !mesh.isReadable)
        {
            return;
        }
        bends.Clear();
        mesh.GetUVs(4, bends);
        if (bends.Count != mesh.vertexCount)
        {
            return;
        }
        points.Clear();
        mesh.GetVertices(points);
        Matrix4x4 toWorld = transform.localToWorldMatrix;
        Matrix4x4 toLocal = transform.worldToLocalMatrix;
        Matrix4x4 bent = other.localToWorldMatrix * bind;
        bool changed = false;
        for (int i = 0; i < points.Count; i++)
        {
            float w = bends[i].x;
            if (w <= 0f)
            {
                continue;
            }
            w = Mathf.Clamp01(w);
            Vector3 p = points[i];
            Vector3 own = toWorld.MultiplyPoint3x4(p);
            Vector3 there = bent.MultiplyPoint3x4(p);
            points[i] = toLocal.MultiplyPoint3x4(own + (there - own) * w);
            bends[i] = new Vector2(0f, bends[i].y);
            changed = true;
        }
        if (!changed)
        {
            return;
        }
        Mesh made = Object.Instantiate(mesh);
        made.name = mesh.name + "_Set";
        made.SetVertices(points);
        made.SetUVs(4, bends);
        made.RecalculateBounds();
        filter.sharedMesh = made;
        Keep(made);
        other = null;
        Bend();
    }

    // The mesh this one made (destroyed with it, or when another replaces it).
    public void Keep(Mesh mesh)
    {
        if (own != null && own != mesh)
        {
            Object.Destroy(own);
        }
        own = mesh;
    }

    // Freezes every bend under the gore whose other bone isn't under keeps.
    public static void Settle(Transform gore, Transform keeps)
    {
        if (gore == null)
        {
            return;
        }
        foreach (GillaWoundBend b in gore.GetComponentsInChildren<GillaWoundBend>(true))
        {
            if (b.other == null)
            {
                continue;
            }
            if (keeps != null && b.other.IsChildOf(keeps))
            {
                continue;
            }
            b.Freeze();
        }
    }
}
