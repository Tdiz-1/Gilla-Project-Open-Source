// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's cut frame: GillaRip cuts every mesh at x = 0 of its own
// mesh space (a rip line jagged by Line(y, z, seed)). Along is the frame a cut
// is made in, so a saw blade (any plane) can rip a mesh the same way:
// In() takes a mesh-space point into the frame (x = distance past the plane),
// Out() takes it back. Middle is the old fixed cut (the mesh's own x = 0).
using System.Globalization;
using UnityEngine;

public static partial class GillaRip
{
    public struct Along
    {
        // Plane normal (the frame's x), the two axes on the plane (y, z),
        // and how far along the normal the plane sits from the mesh origin.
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

        // A frame for the plane {p : dot(p, normal) = off}. y is the mesh's up
        // laid on the plane (forward when the blade lies flat), so the rip
        // pattern is stable for a given plane.
        public static Along Across(Vector3 normal, float off)
        {
            if (normal.sqrMagnitude < 1e-10f || float.IsNaN(normal.x) || float.IsNaN(normal.y) || float.IsNaN(normal.z))
            {
                return Middle;
            }
            Vector3 n = normal.normalized;
            Vector3 y = Vector3.up - n * Vector3.Dot(Vector3.up, n);
            if (y.sqrMagnitude < 0.01f)
            {
                y = Vector3.forward - n * Vector3.Dot(Vector3.forward, n);
            }
            y.Normalize();
            Along a;
            a.n = n;
            a.y = y;
            a.z = Vector3.Cross(n, y);
            a.off = float.IsNaN(off) || float.IsInfinity(off) ? 0f : off;
            return a;
        }

        // default(Along) (all zero) counts as the middle cut too.
        private bool Unset
        {
            get { return n.sqrMagnitude < 0.25f; }
        }

        public bool IsMiddle
        {
            get
            {
                if (Unset)
                {
                    return true;
                }
                return Mathf.Abs(off) < 1e-5f
                    && (n - Vector3.right).sqrMagnitude < 1e-8f
                    && (y - Vector3.up).sqrMagnitude < 1e-8f;
            }
        }

        // Mesh space -> cut frame (x = signed distance past the plane).
        public Vector3 In(Vector3 p)
        {
            if (Unset)
            {
                return p;
            }
            return new Vector3(Vector3.Dot(p, n) - off, Vector3.Dot(p, y), Vector3.Dot(p, z));
        }

        // Cut frame -> mesh space.
        public Vector3 Out(Vector3 q)
        {
            if (Unset)
            {
                return q;
            }
            return n * (q.x + off) + y * q.y + z * q.z;
        }

        // Directions (normals, tangents): rotation only.
        public Vector3 WayIn(Vector3 d)
        {
            if (Unset)
            {
                return d;
            }
            return new Vector3(Vector3.Dot(d, n), Vector3.Dot(d, y), Vector3.Dot(d, z));
        }

        public Vector3 Way(Vector3 d)
        {
            if (Unset)
            {
                return d;
            }
            return n * d.x + y * d.y + z * d.z;
        }

        // Cache key part: "" for the middle cut (so old cut keys stay the same),
        // otherwise the plane rounded to ~1 mm / 0.06 degrees.
        public string Key
        {
            get
            {
                if (IsMiddle)
                {
                    return string.Empty;
                }
                return string.Format(CultureInfo.InvariantCulture, "|{0:F3},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3}@{6:F3}",
                    n.x, n.y, n.z, y.x, y.y, y.z, off);
            }
        }

        public override string ToString()
        {
            return IsMiddle ? "Along(middle)" : "Along" + Key;
        }
    }
}
