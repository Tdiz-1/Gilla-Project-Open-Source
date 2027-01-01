// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Loose pieces (a torn limb, a worn thing knocked off) get a solid hull to land on: every shown, readable mesh under
// the piece gets a child "Hull" with a convex MeshCollider of its mesh. A mesh that's nearly flat along one axis
// (thinner than 12 mm as it's scaled) is thickened first: the copy is two layers pushed apart along that axis, so
// PhysX can still make a convex hull of it. Blood, gore bones, particles and hulls already made are left out.
// Called by Dismemberment.Tear / SpawnPiece and GillaCorpse.KnockOff / Detach.
using System.Collections.Generic;
using UnityEngine;

public static class GillaLooseHull
{
    // Thickened copies, by their source mesh (at most 64 kept: then they're all forgotten).
    private static readonly Dictionary<Mesh, Mesh> thickened = new Dictionary<Mesh, Mesh>();

    // Hulls for the meshes under root; the colliders made.
    public static List<Collider> Add(Transform root)
    {
        List<Collider> made = new List<Collider>();
        if (root == null)
        {
            return made;
        }
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            Mesh mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable || mesh.vertexCount < 4)
            {
                continue;
            }
            if (!mf.gameObject.activeInHierarchy)
            {
                continue;
            }
            if (!mf.TryGetComponent(out MeshRenderer shown) || !shown.enabled)
            {
                continue;
            }
            if (Skipped(mf.transform, root))
            {
                continue;
            }
            if (mf.GetComponent<Collider>() != null)
            {
                continue;
            }
            if (mf.transform.Find("Hull") != null)
            {
                continue;
            }
            GameObject hull = new GameObject("Hull");
            hull.layer = mf.gameObject.layer;
            hull.transform.SetParent(mf.transform, false);
            MeshCollider mc = hull.AddComponent<MeshCollider>();
            mc.convex = true;
            mc.sharedMesh = Thick(mesh, mf.transform.lossyScale);
            made.Add(mc);
        }
        return made;
    }

    // Whether t (or anything above it, up to root) is blood, a gore bone, a hull or a particle system.
    private static bool Skipped(Transform t, Transform root)
    {
        while (t != null && t != root)
        {
            if (t.name.StartsWith("Blood") || t.name.StartsWith("GoreBone_") || t.name == "Hull")
            {
                return true;
            }
            if (t.GetComponent<ParticleSystem>() != null)
            {
                return true;
            }
            t = t.parent;
        }
        return false;
    }

    // The mesh as it is, or (when it's thinner than 12 mm along its thinnest axis as scaled) a copy made of two
    // layers of it, pushed apart along that axis to 12 mm in all.
    private static Mesh Thick(Mesh mesh, Vector3 scale)
    {
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 size = mesh.bounds.extents * 2f;
        Vector3 world = new Vector3(scale.x * size.x, scale.y * size.y, scale.z * size.z);
        int axis;
        float thin;
        if (world.x <= world.y && world.x <= world.z)
        {
            axis = 0;
            thin = world.x;
        }
        else if (world.y <= world.z)
        {
            axis = 1;
            thin = world.y;
        }
        else
        {
            axis = 2;
            thin = world.z;
        }
        if (thin >= 0.012f)
        {
            return mesh;
        }
        float axisScale = axis == 0 ? scale.x : (axis == 2 ? scale.z : scale.y);
        if (axisScale < 1e-05f)
        {
            return mesh;
        }
        if (thickened.TryGetValue(mesh, out Mesh known) && known != null)
        {
            return known;
        }
        if (thickened.Count >= 65)
        {
            thickened.Clear();
        }
        Vector3[] verts = mesh.vertices;
        Vector3[] both = new Vector3[verts.Length * 2];
        Vector3 push = Vector3.zero;
        push[axis] = (0.012f - thin) * 0.5f / axisScale;
        for (int i = 0; i < verts.Length; i++)
        {
            both[i] = verts[i] + push;
            both[i + verts.Length] = verts[i] - push;
        }
        int[] tris = mesh.triangles;
        int[] bothTris = new int[tris.Length * 2];
        for (int i = 0; i < tris.Length; i++)
        {
            bothTris[i] = tris[i];
            bothTris[i + tris.Length] = tris[i] + verts.Length;
        }
        Mesh thick = new Mesh();
        thick.name = mesh.name + "_Thick";
        if (both.Length >= 65536)
        {
            thick.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        thick.vertices = both;
        thick.triangles = bothTris;
        thickened[mesh] = thick;
        return thick;
    }
}
