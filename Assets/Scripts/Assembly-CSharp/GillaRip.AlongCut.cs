// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The build's cuts along a plane (a saw's blade, a door's slab): the same rip as the middle one, made in
// the plane's frame (Along.In) and turned back into the mesh's space (Back). Begun ahead on a worker thread
// (Begin) so they're ready when the saw's through (IsReady), and forgotten when no longer wanted (Forget).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public static partial class GillaRip
{
    // How long the last own (along) cuts took to work out, ms (newest last; diagnostics).
    public static readonly List<float> OwnCutTimes = new List<float>();
    // Points a rim grid couldn't place near any edge (looked through every edge instead).
    public static int RimGridMisses;
    private const int MostOwnCuts = 48;
    private static readonly List<ValueTuple<string, int, int>> ownKeys = new List<ValueTuple<string, int, int>>();
    private static readonly int RipOnProp = Shader.PropertyToID("_RipOn");

    // A cut that isn't one of the prepared middle ones.
    private static bool IsAlongKey(string key)
    {
        return key != null && key.IndexOf('|') >= 0;
    }

    // A crushed mesh (its own dented copy) keeps its name: its cuts are its own.
    private static string NameOf(Mesh m)
    {
        if (m == null)
        {
            return string.Empty;
        }
        return GillaWounds.IsCrushed(m) ? m.name + "#" + m.GetInstanceID().ToString(CultureInfo.InvariantCulture) : m.name;
    }

    private static ValueTuple<string, int, int> KeyOf(Mesh source, int sign, int seed, Along along)
    {
        if (along.IsMiddle)
        {
            return (NameOf(source), sign, seed);
        }
        // An along cut is the mesh's own (two meshes with one name never share a plane's cut).
        return (source.name + "#" + source.GetInstanceID().ToString(CultureInfo.InvariantCulture) + along.Key, sign, seed);
    }

    public static Half Cut(Mesh source, int sign, int seed, Along along)
    {
        if (along.IsMiddle)
        {
            return Cut(source, sign, seed);
        }
        using (CutMark.Auto())
        {
            var key = KeyOf(source, sign, seed, along);
            Task<Half> task;
            if (!cuts.TryGetValue(key, out task) || task.IsCanceled || task.IsFaulted)
            {
                Source read = Read(source);
                Along a = along;
                task = Task.Run(() => Work(read, sign, seed, a));
                Own(key, task);
            }
            return task.Result;
        }
    }

    // Both halves of the mesh along the plane start being cut on a worker thread (drop: no longer wanted).
    public static void Begin(Mesh source, int seed, Along along, CancellationToken drop)
    {
        if (source == null || !source.isReadable)
        {
            return;
        }
        Source r = null;
        for (int side = -1; side <= 1; side += 2)
        {
            var key = KeyOf(source, side, seed, along);
            Task<Half> t;
            if (cuts.TryGetValue(key, out t) && !t.IsCanceled && !t.IsFaulted)
            {
                continue;
            }
            if (r == null)
            {
                r = Read(source);
            }
            Source src = r;
            int sd = side;
            Along a = along;
            Task<Half> task = Task.Run(() => Work(src, sd, seed, a), drop);
            if (along.IsMiddle)
            {
                cuts[key] = task;
            }
            else
            {
                Own(key, task);
            }
        }
    }

    // Both halves along the plane are cut (begun and done).
    public static bool IsReady(Mesh source, int seed, Along along)
    {
        if (source == null)
        {
            return true;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Task<Half> t;
            if (!cuts.TryGetValue(KeyOf(source, side, seed, along), out t) || !t.IsCompleted || t.IsCanceled)
            {
                return false;
            }
        }
        return true;
    }

    // Whether the halves along the plane were begun (done or not).
    internal static bool IsBegun(Mesh source, int seed, Along along)
    {
        if (source == null)
        {
            return false;
        }
        Task<Half> t;
        return cuts.TryGetValue(KeyOf(source, 1, seed, along), out t) && !t.IsCanceled && !t.IsFaulted;
    }

    // The halves along the plane aren't wanted any more (the middle's prepared ones are kept).
    public static void Forget(Mesh source, int seed, Along along)
    {
        if (source == null || along.IsMiddle)
        {
            return;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var key = KeyOf(source, side, seed, along);
            cuts.Remove(key);
            ownKeys.Remove(key);
        }
    }

    // Own cuts are kept a while (the oldest go first) so a body cut again along the same plane is quick.
    private static void Own(ValueTuple<string, int, int> key, Task<Half> task)
    {
        cuts[key] = task;
        ownKeys.Remove(key);
        ownKeys.Add(key);
        while (ownKeys.Count > MostOwnCuts)
        {
            cuts.Remove(ownKeys[0]);
            ownKeys.RemoveAt(0);
        }
    }

    private static Half Work(Source source, int sign, int seed, Along along)
    {
        if (along.IsMiddle)
        {
            return Work(source, sign, seed);
        }
        int n = source.at.Length;
        Source s = new Source();
        s.name = source.name;
        s.at = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            s.at[i] = along.In(source.at[i]);
        }
        Vector3[] faces = source.faces != null && source.faces.Length == n ? source.faces : new Vector3[n];
        s.faces = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            s.faces[i] = along.WayIn(faces[i]);
        }
        s.uv = source.uv != null && source.uv.Length == n ? source.uv : new Vector2[n];
        s.weights = source.weights != null && source.weights.Length == n ? source.weights : new BoneWeight[n];
        s.binds = source.binds;
        s.tris = source.tris;
        Half half = Work(s, sign, seed);
        Back(half, along);
        lock (OwnCutTimes)
        {
            OwnCutTimes.Add(half.took);
            if (OwnCutTimes.Count > 32)
            {
                OwnCutTimes.RemoveAt(0);
            }
        }
        return half;
    }

    // The halves made in the plane's frame, turned back into the mesh's own space.
    private static void Back(Half half, Along along)
    {
        if (half == null || along.IsMiddle)
        {
            return;
        }
        half.middle = along.Out(half.middle);
        Built b = half.builtSkin;
        if (b != null)
        {
            Points(b.at, along);
            Ways(b.normals, along);
            if (b.third != null && !ReferenceEquals(b.third, b.normals))
            {
                Ways(b.third, along);
            }
            if (b.fourth != null && !ReferenceEquals(b.fourth, b.at))
            {
                Points(b.fourth, along);
            }
        }
        b = half.builtInside;
        if (b != null)
        {
            Points(b.at, along);
            if (b.normals != null)
            {
                Ways(b.normals, along);
            }
            Middles(b.second, along);
            if (b.fourth != null && !ReferenceEquals(b.fourth, b.at))
            {
                Ways(b.fourth, along);
            }
        }
    }

    private static void Points(List<Vector3> list, Along along)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            list[i] = along.Out(list[i]);
        }
    }

    private static void Ways(List<Vector3> list, Along along)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            list[i] = along.Way(list[i]);
        }
    }

    // (xyz a point, w a size) lists.
    private static void Middles(List<Vector4> list, Along along)
    {
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            Vector4 v = list[i];
            Vector3 p = along.Out(new Vector3(v.x, v.y, v.z));
            list[i] = new Vector4(p.x, p.y, p.z, v.w);
        }
    }

    public static Mesh Trim(Mesh whole, int sign, int seed, Along along)
    {
        if (along.IsMiddle)
        {
            return Trim(whole, sign, seed);
        }
        Vector3[] verts = whole.vertices;
        int[] tri = whole.triangles;
        List<int> keep = new List<int>(tri.Length);
        for (int t = 0; t < tri.Length; t += 3)
        {
            Vector3 p = along.In((verts[tri[t]] + verts[tri[t + 1]] + verts[tri[t + 2]]) / 3f);
            float x = sign * p.x;
            if (-0.0015f <= x)
            {
                if (x < 0.0175f && Into(p, sign, seed) < 0.008f)
                {
                    continue;
                }
                keep.Add(tri[t]);
                keep.Add(tri[t + 1]);
                keep.Add(tri[t + 2]);
            }
        }
        if (keep.Count == 0)
        {
            return null;
        }
        Mesh mesh = UnityEngine.Object.Instantiate<Mesh>(whole);
        mesh.name = "Corpse_Wall";
        mesh.SetTriangles(keep, 0);
        return mesh;
    }

    public static Task<object> Bones(Mesh whole, float gone, float thick, int sign, int seed, Vector4[] holes, Vector4[] axes, Vector4[] sides, int holeCount, Vector3 faceAt, float faceAcross, Along along)
    {
        if (along.IsMiddle)
        {
            return Bones(whole, gone, thick, sign, seed, holes, axes, sides, holeCount, faceAt, faceAcross);
        }
        GillaWounds.BoneShape s = WoundsShapeOf(whole);
        return Task.Run<object>(() => Bone(s, gone, thick, sign, seed, holes, axes, sides, holeCount, faceAt, faceAcross, along));
    }

    // A bone cut along the plane: its shape (and the holes in it) looked at in the plane's frame, cut as
    // the middle cut is, then turned back.
    private static Built Bone(GillaWounds.BoneShape s, float gone, float thick, int sign, int seed, Vector4[] holes, Vector4[] axes, Vector4[] sides, int holeCount, Vector3 faceAt, float faceAcross, Along along)
    {
        if (s == null)
        {
            return null;
        }
        if (along.IsMiddle)
        {
            return Bone(s, gone, thick, sign, seed, holes, axes, sides, holeCount, faceAt, faceAcross);
        }
        GillaWounds.BoneShape framed = new GillaWounds.BoneShape();
        framed.at = Framed(s.at, along);
        framed.faces = FramedWays(s.faces, along);
        framed.middles = Framed(s.middles, along);
        framed.corners = s.corners;
        framed.across = s.across;
        framed.point = s.point;
        framed.points = s.points;
        framed.bounds = s.bounds;
        int n = holes != null ? Mathf.Min(holeCount, holes.Length) : 0;
        Vector4[] h = new Vector4[Mathf.Max(n, 0)];
        Vector4[] ax = new Vector4[h.Length];
        Vector4[] sd = new Vector4[h.Length];
        for (int i = 0; i < h.Length; i++)
        {
            Vector3 c = along.In(new Vector3(holes[i].x, holes[i].y, holes[i].z));
            h[i] = new Vector4(c.x, c.y, c.z, holes[i].w);
            Vector4 a = axes != null && i < axes.Length ? axes[i] : Vector4.zero;
            Vector3 aw = along.WayIn(new Vector3(a.x, a.y, a.z));
            ax[i] = new Vector4(aw.x, aw.y, aw.z, a.w);
            Vector4 e = sides != null && i < sides.Length ? sides[i] : Vector4.zero;
            Vector3 ew = along.WayIn(new Vector3(e.x, e.y, e.z));
            sd[i] = new Vector4(ew.x, ew.y, ew.z, e.w);
        }
        Built b = Bone(framed, gone, thick, sign, seed, h, ax, sd, h.Length, along.In(faceAt), faceAcross);
        if (b == null)
        {
            return null;
        }
        Points(b.at, along);
        Ways(b.normals, along);
        if (b.fourth != null && !ReferenceEquals(b.fourth, b.at))
        {
            Ways(b.fourth, along);
        }
        Middles(b.second, along);
        return b;
    }

    private static Vector3[] Framed(Vector3[] a, Along along)
    {
        if (a == null) return null;
        Vector3[] r = new Vector3[a.Length];
        for (int i = 0; i < a.Length; i++) r[i] = along.In(a[i]);
        return r;
    }

    private static Vector3[] FramedWays(Vector3[] a, Along along)
    {
        if (a == null) return null;
        Vector3[] r = new Vector3[a.Length];
        for (int i = 0; i < a.Length; i++) r[i] = along.WayIn(a[i]);
        return r;
    }

    // Blends two skin weights (t: how much of b), as the cut's new points get theirs.
    internal static BoneWeight MixWeights(BoneWeight a, BoneWeight b, float t)
    {
        return Mix(a, b, t);
    }

    // The channels Gilla/ApeWounded's flesh needs on a mesh that wasn't cut: UV1 (how far from a tear:
    // far), UV2 the rest-pose normals, UV3 the rest-pose positions. Channels already there are kept.
    public static void FleshChannels(Mesh m)
    {
        if (m == null || !m.isReadable)
        {
            return;
        }
        int n = m.vertexCount;
        if (n == 0)
        {
            return;
        }
        List<Vector2> probe = new List<Vector2>();
        m.GetUVs(1, probe);
        if (probe.Count != n)
        {
            Vector2[] far = new Vector2[n];
            for (int i = 0; i < n; i++) far[i] = new Vector2(1f, 0f);
            m.SetUVs(1, far);
        }
        List<Vector3> probe3 = new List<Vector3>();
        m.GetUVs(2, probe3);
        if (probe3.Count != n)
        {
            Vector3[] normals = m.normals;
            if (normals == null || normals.Length != n)
            {
                m.RecalculateNormals();
                normals = m.normals;
            }
            m.SetUVs(2, normals);
        }
        probe3.Clear();
        m.GetUVs(3, probe3);
        if (probe3.Count != n)
        {
            m.SetUVs(3, m.vertices);
        }
    }

    // Whether any of these materials can draw a cut's flesh (Gilla/ApeWounded's rip).
    public static bool DrawsFlesh(Material[] mats)
    {
        if (mats == null)
        {
            return false;
        }
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && mats[i].HasProperty(RipOnProp))
            {
                return true;
            }
        }
        return false;
    }

    // The rim's edges (YZ) bucketed in squares of `size`, so the nearest edge to a point is looked for in
    // the squares round it, ring by ring, not through every edge.
    private sealed class RimGrid
    {
        private readonly List<ValueTuple<Vector2, Vector2>> edges;
        private readonly float size;
        private readonly float x0;
        private readonly float y0;
        private readonly int across;
        private readonly int down;
        private readonly int[] start;
        private readonly int[] inSquare;
        private readonly int[] seen;
        private int look;

        public RimGrid(List<ValueTuple<Vector2, Vector2>> edges, float size)
        {
            this.edges = edges ?? new List<ValueTuple<Vector2, Vector2>>();
            seen = new int[this.edges.Count];
            if (this.edges.Count == 0)
            {
                this.size = 1f;
                start = new int[1];
                inSquare = new int[0];
                return;
            }
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 hi = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < this.edges.Count; i++)
            {
                lo = Vector2.Min(lo, Vector2.Min(this.edges[i].Item1, this.edges[i].Item2));
                hi = Vector2.Max(hi, Vector2.Max(this.edges[i].Item1, this.edges[i].Item2));
            }
            // never more than 256 squares a side (a huge rim gets bigger squares)
            float s = Mathf.Max(size, 1e-4f);
            s = Mathf.Max(s, Mathf.Max(hi.x - lo.x, hi.y - lo.y) / 256f);
            this.size = s;
            x0 = lo.x;
            y0 = lo.y;
            across = Mathf.Clamp(Mathf.FloorToInt((hi.x - lo.x) / s) + 1, 1, 257);
            down = Mathf.Clamp(Mathf.FloorToInt((hi.y - lo.y) / s) + 1, 1, 257);
            int[] count = new int[across * down + 1];
            for (int e = 0; e < this.edges.Count; e++)
            {
                Span(e, sq => count[sq + 1]++);
            }
            for (int i = 1; i < count.Length; i++)
            {
                count[i] += count[i - 1];
            }
            start = count;
            inSquare = new int[count[count.Length - 1]];
            int[] fill = new int[across * down];
            for (int e = 0; e < this.edges.Count; e++)
            {
                int edge = e;
                Span(e, sq => inSquare[start[sq] + fill[sq]++] = edge);
            }
        }

        private int Col(float x)
        {
            return Mathf.Clamp(Mathf.FloorToInt((x - x0) / size), 0, across - 1);
        }

        private int Row(float y)
        {
            return Mathf.Clamp(Mathf.FloorToInt((y - y0) / size), 0, down - 1);
        }

        // Every square edge e's bounds cover.
        private void Span(int e, Action<int> each)
        {
            Vector2 a = edges[e].Item1;
            Vector2 b = edges[e].Item2;
            int c0 = Col(Mathf.Min(a.x, b.x));
            int c1 = Col(Mathf.Max(a.x, b.x));
            int r0 = Row(Mathf.Min(a.y, b.y));
            int r1 = Row(Mathf.Max(a.y, b.y));
            for (int r = r0; r <= r1; r++)
            {
                for (int c = c0; c <= c1; c++)
                {
                    each(r * across + c);
                }
            }
        }

        // The distance from p to the nearest edge (float.MaxValue when there are none).
        public float Nearest(Vector2 p)
        {
            if (edges.Count == 0)
            {
                return float.MaxValue;
            }
            look++;
            if (look == int.MaxValue)
            {
                look = 1;
                Array.Clear(seen, 0, seen.Length);
            }
            // p's square, clamped to the grid; a point off the grid is first brought to its edge, and
            // everything's at least that far.
            float gx = (p.x - x0) / size;
            float gy = (p.y - y0) / size;
            int pc = Mathf.Clamp(Mathf.FloorToInt(gx), 0, across - 1);
            int pr = Mathf.Clamp(Mathf.FloorToInt(gy), 0, down - 1);
            float best = float.MaxValue;
            int most = Mathf.Max(across, down);
            for (int ring = 0; ring <= most; ring++)
            {
                // every edge nearer than (ring - 1) squares has been looked at by now
                if (ring > 0 && best <= (ring - 1) * size)
                {
                    return best;
                }
                for (int r = pr - ring; r <= pr + ring; r++)
                {
                    if (r < 0 || r >= down) continue;
                    bool edgeRow = r == pr - ring || r == pr + ring;
                    for (int c = pc - ring; c <= pc + ring; c++)
                    {
                        if (c < 0 || c >= across) continue;
                        if (!edgeRow && c != pc - ring && c != pc + ring) continue;
                        int sq = r * across + c;
                        for (int k = start[sq]; k < start[sq + 1]; k++)
                        {
                            int e = inSquare[k];
                            if (seen[e] == look) continue;
                            seen[e] = look;
                            float d = ToSegment(p, edges[e].Item1, edges[e].Item2);
                            if (d < best) best = d;
                        }
                    }
                }
            }
            if (best == float.MaxValue)
            {
                RimGridMisses++;
                for (int e = 0; e < edges.Count; e++)
                {
                    float d = ToSegment(p, edges[e].Item1, edges[e].Item2);
                    if (d < best) best = d;
                }
            }
            return best;
        }
    }
}
