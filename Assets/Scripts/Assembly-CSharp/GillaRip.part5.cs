// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// GillaRip part 5 (EarClip, Flip, Bones/Bone, BoneMesh, Trim): rebuilt from the decompiled build.

using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public static partial class GillaRip
{
    // Fills the loop c.at[start .. start+count) (looked at in the y/z plane) with triangles into c.tris[0].
    // Returns how many times no clean ear was found and the sharpest corner was cut instead.
    private static int EarClip(Shape c, int start, int count)
    {
        float Turn(Vector2 a, Vector2 b, Vector2 d)
        {
            return (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
        }

        List<int> idx = new List<int>(count);
        for (int k = 0; k < count; k++)
        {
            idx.Add(start + k);
        }
        if (count >= 1)
        {
            float area = 0f;
            for (int k = 1; k <= count; k++)
            {
                Vector3 a = c.at[idx[k - 1]];
                Vector3 b = c.at[idx[k == count ? 0 : k]];
                area += a.y * b.z - a.z * b.y;
            }
            if (area < 0f)
            {
                idx.Reverse();
            }
        }

        List<int> outTris = c.tris[0];
        int forced = 0;
        int n = idx.Count;
        int from = 0;
        while (n > 3)
        {
            int ear = -1;
            for (int k = 0; k < n && ear < 0; k++)
            {
                int i = (k + from) % n;
                int prev = (n - 1 + i) % n;
                int next = (i + 1) % n;
                Vector3 pa = c.at[idx[prev]];
                Vector3 pb = c.at[idx[i]];
                Vector3 pd = c.at[idx[next]];
                Vector2 a = new Vector2(pa.y, pa.z);
                Vector2 b = new Vector2(pb.y, pb.z);
                Vector2 d = new Vector2(pd.y, pd.z);
                if (Turn(a, b, d) > 1e-9f)
                {
                    bool blocked = false;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == next || j == i || j == prev) continue;
                        Vector3 pp = c.at[idx[j]];
                        Vector2 p = new Vector2(pp.y, pp.z);
                        if (Turn(a, b, p) >= 0f && Turn(b, d, p) >= 0f && Turn(d, a, p) >= 0f)
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (!blocked)
                    {
                        ear = i;
                    }
                }
            }
            if (ear < 0)
            {
                // No clean ear: cut the corner that turns most.
                forced++;
                float best = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    Vector3 pa = c.at[idx[(n + i - 1) % n]];
                    Vector3 pb = c.at[idx[i]];
                    Vector3 pd = c.at[idx[i + 1 == n ? 0 : i + 1]];
                    float t = (pb.y - pa.y) * (pd.z - pa.z) - (pb.z - pa.z) * (pd.y - pa.y);
                    if (t > best)
                    {
                        best = t;
                        ear = i;
                    }
                }
            }
            outTris.Add(idx[(n - 1 + ear) % n]);
            outTris.Add(idx[ear]);
            from = ear + 1;
            outTris.Add(idx[from % n]);
            idx.RemoveAt(ear);
            n = idx.Count;
        }
        outTris.Add(idx[0]);
        outTris.Add(idx[1]);
        outTris.Add(idx[2]);
        return forced;
    }

    // Edge flips (in the y/z plane) on c.tris[0] until no pair of triangles wants flipping, at most 40 passes.
    private static void Flip(Shape c)
    {
        // Cotangent of the corner at d of the triangle (a, b, d).
        float Across(int a, int b, int d)
        {
            Vector3 pa = c.at[a];
            Vector3 pb = c.at[b];
            Vector3 pd = c.at[d];
            float ux = pa.y - pd.y;
            float uy = pa.z - pd.z;
            float vx = pb.y - pd.y;
            float vy = pb.z - pd.z;
            return (ux * vx + uy * vy) / Mathf.Max(Mathf.Abs(ux * vy - uy * vx), 1e-12f);
        }

        float Turn(Vector2 a, Vector2 b, Vector2 d)
        {
            return (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
        }

        List<int> tris = c.tris[0];
        for (int pass = 0; pass < 40; pass++)
        {
            Dictionary<long, int> edges = new Dictionary<long, int>();
            HashSet<int> done = new HashSet<int>();
            bool changed = false;
            for (int t = 0; t < tris.Count; t += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int a = tris[t + k];
                    int b = tris[t + (k == 2 ? 0 : k + 1)];
                    int o = tris[t + (k + 2) % 3];
                    long key = a < b
                        ? ((long)a << 32) | (uint)b
                        : ((long)b << 32) | (uint)a;
                    if (edges.TryGetValue(key, out int other))
                    {
                        edges.Remove(key);
                        int tri = other / 3 * 3;
                        if (done.Contains(tri)) continue;
                        int r = other - tri;
                        int oa = tris[other];
                        int ob = tris[tri + (r + 1) % 3];
                        int oo = tris[tri + (r + 2) % 3];
                        if (Across(a, b, o) + Across(oa, ob, oo) >= -1e-5f) continue;
                        Vector3 p0 = c.at[a];
                        Vector3 p1 = c.at[b];
                        Vector3 pc = c.at[o];
                        Vector3 pd = c.at[oo];
                        Vector2 from = new Vector2(pc.y, pc.z);
                        Vector2 to = new Vector2(pd.y, pd.z);
                        // Only flip when the new edge o-oo crosses the old one (a and b on opposite sides).
                        if (Turn(from, to, new Vector2(p0.y, p0.z)) * Turn(from, to, new Vector2(p1.y, p1.z)) >= 0f) continue;
                        tris[t] = o;
                        tris[t + 1] = a;
                        tris[t + 2] = oo;
                        tris[tri] = oo;
                        tris[tri + 1] = b;
                        tris[tri + 2] = o;
                        done.Add(t);
                        done.Add(tri);
                        changed = true;
                        break;
                    }
                    else
                    {
                        edges[key] = t + k;
                    }
                }
            }
            if (!changed) return;
        }
    }

    public static Task<object> Bones(Mesh whole, float gone, float thick, int sign, int seed, Vector4[] holes, Vector4[] axes, Vector4[] sides, int holeCount, Vector3 faceAt, float faceAcross)
    {
        return Bones(whole, gone, thick, sign, seed, holes, axes, sides, holeCount, faceAt, faceAcross, Along.Middle);
    }

    public static Task<object> Bones(Mesh whole, float gone, float thick, int sign, int seed, Vector4[] holes, Vector4[] axes, Vector4[] sides, int holeCount, Vector3 faceAt, float faceAcross, Along along)
    {
        // The shape is read here (main thread); the bone is built on a worker.
        GillaWounds.BoneShape s = GillaWounds.ShapeOf(whole);
        return GillaThreads.Run<object>(() => Bone(s, gone, thick, sign, seed, holes, axes, sides, holeCount, faceAt, faceAcross, along));
    }

    public static Mesh BoneMesh(object made)
    {
        if (made is Built built)
        {
            return Make(built);
        }
        return null;
    }

    // The kept part of a bone: triangles on the kept side of the cut (tested in the cut's frame) and out of the
    // holes, with walls of depth thick along the open edges. Vertices stay in the bone's own space.
    private static Built Bone(GillaWounds.BoneShape s, float gone, float thick, int sign, int seed, Vector4[] holes, Vector4[] axes, Vector4[] sides, int holeCount, Vector3 faceAt, float faceAcross, Along along)
    {
        int n = s.middles.Length;
        byte[] state = new byte[n]; // 0 = hidden, 1 = kept, 2 = gone
        float visible = 0.01f;
        for (int i = 0; i < n; i++)
        {
            Vector3 m = s.middles[i];
            float into = Into(along.In(m), sign, seed);
            float jag = GillaWounds.Jag(m, 0.03f);
            bool near = false;
            bool hit = false;
            for (int h = 0; h < holeCount; h++)
            {
                if (holes[h].w < 0.001f) continue;
                float o = GillaWounds.OutOf(m, holes[h], axes[h], sides[h]);
                near |= o < 1.5f;
                if (o <= 0.4f || o / gone + GillaWounds.Jag(m, holes[h].w) < 1f)
                {
                    hit = true;
                }
            }
            into += jag * 0.004f;
            if (into < 0f || hit)
            {
                state[i] = 2;
            }
            else if (!(into >= visible && !near))
            {
                state[i] = 1;
            }
        }

        // Kept triangles with at most one kept-or-open neighbour go too (twice).
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < n; i++)
            {
                if (state[i] != 1) continue;
                int open = 0;
                for (int k = 0; k < 3; k++)
                {
                    int nb = s.across[i * 3 + k];
                    if (nb < 0 || state[nb] != 2) open++;
                }
                if (open <= 1) state[i] = 2;
            }
        }

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> faces = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector4> opening = new List<Vector4>();
        List<Vector2> depth = new List<Vector2>();
        List<Vector3> wayOut = new List<Vector3>();
        List<int> tris = new List<int>();
        Vector3 way = along.Way(Vector3.right * (float)(-sign));
        Vector4 open4 = new Vector4(faceAt.x, faceAt.y, faceAt.z, faceAcross);

        int Put(Vector3 at, Vector3 face, float isBreak, float byBreak)
        {
            verts.Add(at);
            faces.Add(face);
            uv.Add(new Vector2(isBreak, byBreak));
            opening.Add(open4);
            float d = Into(along.In(at), sign, seed) / visible;
            d = d < 0f ? 0f : (d <= 1f ? d : 1f);
            depth.Add(new Vector2(d * 0.34f, 0.5f));
            wayOut.Add(way);
            return verts.Count - 1;
        }

        // Points on an edge between a kept and a gone triangle.
        bool[] edge = new bool[s.points];
        for (int i = 0; i < n; i++)
        {
            if (state[i] != 1) continue;
            for (int k = 0; k < 3; k++)
            {
                int nb = s.across[i * 3 + k];
                if (nb >= 0 && state[nb] == 2)
                {
                    edge[s.point[s.corners[i * 3 + k]]] = true;
                    edge[s.point[s.corners[i * 3 + (k == 2 ? 0 : k + 1)]]] = true;
                }
            }
        }

        int[] map = new int[s.points];
        for (int i = 0; i < map.Length; i++)
        {
            map[i] = -1;
        }

        for (int i = 0; i < n; i++)
        {
            if (state[i] != 1) continue;
            for (int k = 0; k < 3; k++)
            {
                int c = s.corners[i * 3 + k];
                int pt = s.point[c];
                int v = map[pt];
                if (v < 0)
                {
                    v = Put(s.at[c], s.faces[c], 0f, edge[pt] ? 1f : 0f);
                    map[pt] = v;
                }
                tris.Add(v);
            }
            if (thick > 0f)
            {
                for (int k = 0; k < 3; k++)
                {
                    int nb = s.across[i * 3 + k];
                    if (nb < 0 || state[nb] != 2) continue;
                    int c0 = s.corners[i * 3 + k];
                    int c1 = s.corners[i * 3 + (k == 2 ? 0 : k + 1)];
                    Vector3 a = s.at[c0];
                    Vector3 b = s.at[c1];
                    Vector3 n0 = s.faces[c0].normalized;
                    Vector3 n1 = s.faces[c1].normalized;
                    Vector3 e = b - a;
                    Vector3 wall = Vector3.Cross(e, s.faces[c0] + s.faces[c1]).normalized;
                    if (Vector3.Dot(wall, s.middles[nb] - (a + b) * 0.5f) < 0f)
                    {
                        wall = -wall;
                    }
                    Vector3 aIn = a - n0 * thick;
                    Vector3 bIn = b - n1 * thick;
                    int i0 = Put(a, wall, 1f, 1f);
                    int i1 = Put(b, wall, 1f, 1f);
                    int i2 = Put(bIn, wall, 1f, 1f);
                    int i3 = Put(aIn, wall, 1f, 1f);
                    float f = Vector3.Dot(Vector3.Cross(e, bIn - a), wall);
                    tris.Add(i0);
                    tris.Add(f > 0f ? i1 : i2);
                    tris.Add(f > 0f ? i2 : i1);
                    tris.Add(i0);
                    tris.Add(f > 0f ? i2 : i3);
                    tris.Add(f > 0f ? i3 : i2);
                }
            }
        }

        if (tris.Count == 0)
        {
            return null;
        }
        Built built = new Built();
        built.name = "Corpse_Bone";
        built.at = verts;
        built.normals = faces;
        built.uv = uv;
        built.second = opening;
        built.thirdShort = depth;
        built.fourth = wayOut;
        built.tris = new List<int>[] { tris };
        return built;
    }

    public static Mesh Trim(Mesh whole, int sign, int seed)
    {
        return Trim(whole, sign, seed, Along.Middle);
    }

    // A copy of whole with only the triangles on the kept side of the cut (tested in the cut's frame).
    public static Mesh Trim(Mesh whole, int sign, int seed, Along along)
    {
        Vector3[] verts = whole.vertices;
        int[] tri = whole.triangles;
        List<int> keep = new List<int>(tri.Length);
        for (int t = 0; t < tri.Length; t += 3)
        {
            Vector3 p = along.In((verts[tri[t]] + verts[tri[t + 1]] + verts[tri[t + 2]]) / 3f);
            float x = p.x * sign;
            if (x < -0.00149999931f) continue;
            if (x < 0.0175f && Into(p, sign, seed) < 0.008f) continue;
            keep.Add(tri[t]);
            keep.Add(tri[t + 1]);
            keep.Add(tri[t + 2]);
        }
        if (keep.Count == 0)
        {
            return null;
        }
        Mesh mesh = Object.Instantiate<Mesh>(whole);
        mesh.name = "Corpse_Wall";
        mesh.SetTriangles(keep, 0);
        return mesh;
    }
}
