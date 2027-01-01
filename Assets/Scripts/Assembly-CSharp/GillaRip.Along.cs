// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// The cut frame: GillaRip cuts every mesh at x = 0 of the frame (a rip line jagged by Line(y, z, seed)).
// Along is the frame a cut is made in, so a saw blade (any plane) rips a mesh the same way: In() takes a
// mesh-space point into the frame (x = distance past the plane), Out() takes it back. Middle is the fixed
// cut (the mesh's own x = 0).
using UnityEngine;

public static partial class GillaRip
{
    public struct Along
    {
        // The plane's normal (the frame's x), the two axes on the plane (y, z), and how far along the
        // normal the plane sits from the mesh's origin.
        public Vector3 n;
        public Vector3 y;
        public Vector3 z;
        public float off;

        public static Along Middle
        {
            get
            {
                Along a;
                a.n = Vector3.right;
                a.y = Vector3.up;
                a.z = Vector3.forward;
                a.off = 0f;
                return a;
            }
        }

        // The frame of the plane {p : dot(p, normal) = off}: z is the mesh's forward laid on the plane (up
        // when the plane faces forward), y = z x n.
        public static Along Across(Vector3 normal, float off)
        {
            Vector3 n = normal.sqrMagnitude > 1e-8f ? normal.normalized : Vector3.right;
            Vector3 z = Vector3.forward - n * n.z;
            if (z.sqrMagnitude < 0.0001f)
            {
                z = Vector3.up - n * n.y;
            }
            z = z.normalized;
            Along a;
            a.n = n;
            a.y = Vector3.Cross(z, n);
            a.z = z;
            a.off = off;
            return a;
        }

        public bool IsMiddle
        {
            get { return (n - Vector3.right).sqrMagnitude < 1e-10f && off == 0f; }
        }

        // Mesh space -> cut frame (x = signed distance past the plane).
        public Vector3 In(Vector3 p)
        {
            return new Vector3(Vector3.Dot(p, n) - off, Vector3.Dot(p, y), Vector3.Dot(p, z));
        }

        // Cut frame -> mesh space.
        public Vector3 Out(Vector3 q)
        {
            return n * (q.x + off) + y * q.y + z * q.z;
        }

        // Directions (normals): rotation only.
        public Vector3 WayIn(Vector3 d)
        {
            return new Vector3(Vector3.Dot(d, n), Vector3.Dot(d, y), Vector3.Dot(d, z));
        }

        public Vector3 Way(Vector3 d)
        {
            return n * d.x + y * d.y + z * d.z;
        }

        // The cut cache key's part: "" for the middle cut, else the plane ("|nx,ny,nz,off").
        public string Key
        {
            get
            {
                if (IsMiddle)
                {
                    return "";
                }
                return string.Concat(new string[]
                {
                    "|", n.x.ToString("F3"), ",", n.y.ToString("F3"), ",", n.z.ToString("F3"), ",", off.ToString("F4")
                });
            }
        }
    }
}
