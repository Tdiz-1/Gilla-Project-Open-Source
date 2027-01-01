// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (Work, Back, Skin, Shape; not the original source).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public static partial class GillaRip
{
    // Cuts a mesh in its own space (the plain middle cut).
    private static GillaRip.Half Work(GillaRip.Source source, int sign, int seed)
    {
        return Work(source, sign, seed, Along.Middle);
    }

    // Cuts one half off a mesh: copies it into a Shape (turned into the plane's frame when the cut
    // isn't the middle one), drops the triangles wholly on the far side, splits the edges near the
    // plane finer, clips along the torn line, builds the skin and the flesh bowl, then turns the
    // result back. Cuts off the middle leave a timing line in OwnCutTimes.
    private static GillaRip.Half Work(GillaRip.Source source, int sign, int seed, GillaRip.Along along)
    {
        // Captured by the build's <>c__DisplayClass47_0 (gone, sign, seed).
        float gone = 0f;
        Stopwatch watch = Stopwatch.StartNew();
        Shape s = new Shape();
        s.at.AddRange(source.at);
        s.faces.AddRange(source.faces);
        s.uv.AddRange(source.uv);
        s.weights.AddRange(source.weights);
        s.tris = new List<int>[source.tris.Length];
        if (!along.IsMiddle)
        {
            // Into the plane's frame: the cut is then always across x.
            for (int i = 0; i < s.at.Count; i++)
            {
                s.at[i] = along.In(s.at[i]);
                s.faces[i] = along.WayIn(s.faces[i]);
            }
        }
        gone = 0.024f;
        float facing = 0f;
        for (int t = 0; t < s.tris.Length; t++)
        {
            int[] tri = source.tris[t];
            List<int> kept = new List<int>(tri.Length / 2);
            for (int i = 0; i < tri.Length; i += 3)
            {
                Vector3 a = s.at[tri[i]];
                Vector3 b = s.at[tri[i + 1]];
                Vector3 c = s.at[tri[i + 2]];
                Vector3 face = s.faces[tri[i]];
                float fs = (float)sign;
                // Keep a triangle unless all three corners are past the plane by more than "gone".
                if (!(a.x * fs < -gone) || !(b.x * fs < -gone) || !(c.x * fs < -gone))
                {
                    kept.Add(tri[i]);
                    kept.Add(tri[i + 1]);
                    kept.Add(tri[i + 2]);
                }
                // Which way the mesh winds against its normals (decides the bowl's handedness).
                facing += Vector3.Dot(Vector3.Cross(b - a, c - a), face);
            }
            s.tris[t] = kept;
        }

        // <Work>b__0: split an edge when it is long enough and lies near (or across) the plane.
        Func<Vector3, Vector3, bool> splits = (p, q) =>
        {
            if ((p - q).sqrMagnitude <= 0.0001f)
            {
                return false;
            }
            if (Mathf.Min(Mathf.Abs(p.x), Mathf.Abs(q.x)) < gone)
            {
                return true;
            }
            return p.x * q.x < 0f;
        };

        double read = watch.Elapsed.TotalMilliseconds;
        if (seed != 9)
        {
            s.Refine(splits, 5);
        }
        double finer = watch.Elapsed.TotalMilliseconds;
        // <Work>g__Over|1
        List<ValueTuple<int, int>> rim = s.Clip(p => Into(p, sign, seed));
        double clipped = watch.Elapsed.TotalMilliseconds;
        Half half = new Half();
        float tearScale = seed == 9 ? 1.8f : 1f;
        half.builtSkin = Skin(s, source, p => Into(p, sign, seed), tearScale);
        double skinned = watch.Elapsed.TotalMilliseconds;
        float readMs = (float)read;
        half.laps[0] = readMs;
        float finerMs = (float)finer;
        half.laps[1] = finerMs - readMs;
        float clippedMs = (float)clipped;
        half.laps[2] = clippedMs - finerMs;
        half.laps[3] = (float)skinned - clippedMs;
        half.rimEdges = rim.Count;
        float handed = facing < 0f ? -1f : 1f;
        Bowl(s, rim, source, half, sign, seed, handed, watch);
        if (!along.IsMiddle)
        {
            Back(half, along);
        }
        half.took = (float)watch.ElapsedMilliseconds;
        if (along.IsMiddle)
        {
            return half;
        }

        float[] laps = half.laps;
        object[] first = new object[9];
        first[0] = source.name;
        first[1] = sign > 0 ? "+" : "-";
        first[2] = half.took;
        first[3] = laps[0];
        first[4] = laps[1];
        first[5] = laps[2];
        first[6] = laps[3];
        first[7] = laps[4];
        first[8] = laps[5];
        string head = string.Format("{0} {1}: {2:0} ms (read {3:0}, finer skin {4:0}, clip {5:0}, kept {6:0}, loops filled {7:0}, finer flesh {8:0}, ", first);
        object[] second = new object[6];
        second[0] = laps[6];
        second[1] = laps[7];
        second[2] = laps[8];
        second[3] = half.builtSkin != null ? half.builtSkin.at.Count : 0;
        second[4] = half.rimEdges;
        second[5] = half.fleshPoints;
        string middle = string.Format("depths {0:0}, rim ways {1:0}, rest {2:0}); {3} skin points, {4} rim edges, {5} flesh points; ", second);
        object[] third = new object[5];
        third[0] = half.loops;
        third[1] = half.covered;
        third[2] = half.open;
        third[3] = half.slivers;
        third[4] = half.crossed;
        string tail = string.Format("{0} loops ({1} inside others, {2} open bits, {3} slivers, {4} ears where its rim crossed itself)", third);
        OwnCutTimes.Enqueue(head + middle + tail);
        while (OwnCutTimes.Count > 64)
        {
            string dropped;
            OwnCutTimes.TryDequeue(out dropped);
        }
        return half;
    }

    // The half made in the plane's frame, turned back into the mesh's own space.
    private static void Back(GillaRip.Half half, GillaRip.Along along)
    {
        Built skin = half.builtSkin;
        if (skin != null)
        {
            for (int i = 0; i < skin.at.Count; i++)
            {
                skin.at[i] = along.Out(skin.at[i]);
            }
            for (int i = 0; i < skin.normals.Count; i++)
            {
                skin.normals[i] = along.Way(skin.normals[i]);
            }
        }
        half.middle = along.Out(half.middle);
        Built inside = half.builtInside;
        if (inside == null)
        {
            return;
        }
        for (int i = 0; i < inside.at.Count; i++)
        {
            inside.at[i] = along.Out(inside.at[i]);
        }
        if (inside.fourth != null)
        {
            for (int i = 0; i < inside.fourth.Count; i++)
            {
                inside.fourth[i] = along.Way(inside.fourth[i]);
            }
        }
        if (inside.second != null)
        {
            // Each flesh point's "middle" (xyz) is the half's middle, now in mesh space; w is kept.
            for (int i = 0; i < inside.second.Count; i++)
            {
                Vector4 v = inside.second[i];
                inside.second[i] = new Vector4(half.middle.x, half.middle.y, half.middle.z, v.w);
            }
        }
    }

    // The kept skin: only the points the clipped triangles still use, with the tear depth
    // (how far past the torn line, scaled by tearScale) in the second UV channel.
    private static GillaRip.Built Skin(GillaRip.Shape s, GillaRip.Source source, Func<Vector3, float> over, float tearScale)
    {
        int[] remap = new int[s.at.Count];
        for (int i = 0; i < remap.Length; i++)
        {
            remap[i] = -1;
        }
        List<Vector3> at = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Vector2> depth = new List<Vector2>();
        List<BoneWeight> weights = new List<BoneWeight>();
        List<int>[] tris = new List<int>[s.tris.Length];
        for (int t = 0; t < tris.Length; t++)
        {
            tris[t] = new List<int>(s.tris[t].Count);
            foreach (int v in s.tris[t])
            {
                if (remap[v] < 0)
                {
                    remap[v] = at.Count;
                    at.Add(s.at[v]);
                    normals.Add(s.faces[v]);
                    uv.Add(s.uv[v]);
                    weights.Add(s.weights[v]);
                    float o = over(s.at[v]);
                    depth.Add(new Vector2((o < 0f ? 0f : o) * tearScale, 0f));
                }
                tris[t].Add(remap[v]);
            }
        }
        Built built = new Built();
        built.name = source.name + "_Half";
        built.at = at;
        built.normals = normals;
        built.uv = uv;
        built.secondShort = depth;
        built.third = normals;
        built.fourth = at;
        built.weights = weights.ToArray();
        built.binds = source.binds;
        built.tris = tris;
        return built;
    }


    // A mesh being cut: points with their normals, uvs and bone weights, and one triangle list per submesh.
    private class Shape
    {
        public readonly List<Vector3> at = new List<Vector3>();
        public readonly List<Vector3> faces = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<BoneWeight> weights = new List<BoneWeight>();
        public List<int>[] tris;

        // A new point part way (t) from a to b; returns its index.
        public int Between(int a, int b, float t)
        {
            at.Add(Vector3.Lerp(at[a], at[b], t));
            faces.Add(Vector3.Lerp(faces[a], faces[b], t).normalized);
            uv.Add(Vector2.Lerp(uv[a], uv[b], t));
            weights.Add(Mix(weights[a], weights[b], t));
            return at.Count - 1;
        }

        // Splits every edge "splits" picks at its middle (shared across triangles), up to "passes"
        // times or until nothing more splits.
        public void Refine(Func<Vector3, Vector3, bool> splits, int passes)
        {
            if (passes < 1)
            {
                return;
            }
            int pass = 0;
            bool changed;
            do
            {
                Dictionary<long, int> mids = new Dictionary<long, int>();
                changed = false;
                for (int t = 0; t < tris.Length; t++)
                {
                    List<int> old = tris[t];
                    List<int> now = new List<int>(old.Count);

                    // <Refine>g__Mid|6_0
                    int Mid(int x, int y)
                    {
                        long key = x < y ? (((long)x << 32) | (uint)y) : (((long)y << 32) | (uint)x);
                        int found;
                        if (mids.TryGetValue(key, out found))
                        {
                            return found;
                        }
                        found = splits(at[x], at[y]) ? Between(x < y ? x : y, x > y ? x : y, 0.5f) : -1;
                        mids[key] = found;
                        return found;
                    }

                    // <Refine>g__Add|6_1
                    void Add(int x, int y, int z)
                    {
                        now.Add(x);
                        now.Add(y);
                        now.Add(z);
                    }

                    for (int i = 0; i < old.Count; i += 3)
                    {
                        int a = old[i];
                        int b = old[i + 1];
                        int c = old[i + 2];
                        int ab = Mid(a, b);
                        int bc = Mid(b, c);
                        int ca = Mid(c, a);
                        int count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                        if (count == 3)
                        {
                            Add(a, ab, ca);
                            Add(ab, b, bc);
                            Add(ca, bc, c);
                            Add(ab, bc, ca);
                        }
                        else if (count == 1)
                        {
                            if (ab >= 0)
                            {
                                Add(a, ab, c);
                                Add(ab, b, c);
                            }
                            else if (bc >= 0)
                            {
                                Add(a, b, bc);
                                Add(a, bc, c);
                            }
                            else
                            {
                                Add(a, b, ca);
                                Add(b, c, ca);
                            }
                        }
                        else if (count == 0)
                        {
                            Add(a, b, c);
                            continue;
                        }
                        else if (ca < 0)
                        {
                            Add(ab, b, bc);
                            Add(a, ab, bc);
                            Add(a, bc, c);
                        }
                        else if (ab < 0)
                        {
                            Add(bc, c, ca);
                            Add(b, bc, ca);
                            Add(b, ca, a);
                        }
                        else
                        {
                            Add(ca, a, ab);
                            Add(c, ca, ab);
                            Add(c, ab, b);
                        }
                        changed = true;
                    }
                    tris[t] = now;
                }
                pass++;
            }
            while (changed && pass != passes);
        }

        // Keeps the side where into(p) >= 0, cutting the triangles that cross; returns the rim
        // edges (new point pairs) along the cut.
        public List<ValueTuple<int, int>> Clip(Func<Vector3, float> into)
        {
            List<ValueTuple<int, int>> rim = new List<ValueTuple<int, int>>();
            Dictionary<long, int> on = new Dictionary<long, int>();

            // <Clip>g__Cross|7_0: where the edge keep->gone meets the line (8 halvings).
            int Cross(int keep, int gone)
            {
                long key = ((long)keep << 32) | (uint)gone;
                int found;
                if (on.TryGetValue(key, out found))
                {
                    return found;
                }
                float lo = 0f;
                float hi = 1f;
                for (int k = 8; k != 0; k--)
                {
                    float mid = (hi + lo) * 0.5f;
                    if (into(Vector3.Lerp(at[keep], at[gone], mid)) < 0f)
                    {
                        hi = mid;
                    }
                    else
                    {
                        lo = mid;
                    }
                }
                found = Between(keep, gone, lo);
                on[key] = found;
                return found;
            }

            float[] values = new float[at.Count];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = into(at[i]);
            }
            for (int t = 0; t < tris.Length; t++)
            {
                List<int> old = tris[t];
                List<int> now = new List<int>(old.Count);
                for (int i = 0; i < old.Count; i += 3)
                {
                    int a = old[i];
                    int b = old[i + 1];
                    int c = old[i + 2];
                    float va = values[a];
                    float vb = values[b];
                    float vc = values[c];
                    int count = (va >= 0f ? 1 : 0) + (vb >= 0f ? 1 : 0) + (vc >= 0f ? 1 : 0);
                    if (count == 0)
                    {
                        continue;
                    }
                    if (count == 3)
                    {
                        now.Add(a);
                        now.Add(b);
                        now.Add(c);
                        continue;
                    }
                    // The lone corner (the one on its own side), the corner before it and the one after it.
                    bool two = count != 1;
                    int lone;
                    int before;
                    int after;
                    if ((vb >= 0f) != two)
                    {
                        lone = b;
                        before = a;
                        after = c;
                    }
                    else if ((vc >= 0f) != two)
                    {
                        lone = c;
                        before = b;
                        after = a;
                    }
                    else
                    {
                        lone = a;
                        before = c;
                        after = b;
                    }
                    if (count == 1)
                    {
                        int toAfter = Cross(lone, after);
                        int toBefore = Cross(lone, before);
                        now.Add(lone);
                        now.Add(toAfter);
                        now.Add(toBefore);
                        rim.Add(new ValueTuple<int, int>(toAfter, toBefore));
                    }
                    else
                    {
                        int fromAfter = Cross(after, lone);
                        int fromBefore = Cross(before, lone);
                        now.Add(fromAfter);
                        now.Add(after);
                        now.Add(before);
                        now.Add(fromAfter);
                        now.Add(before);
                        now.Add(fromBefore);
                        rim.Add(new ValueTuple<int, int>(fromBefore, fromAfter));
                    }
                }
                tris[t] = now;
            }
            return rim;
        }
    }
}
