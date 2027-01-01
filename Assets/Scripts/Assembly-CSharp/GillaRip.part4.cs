// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build (ISIL + ARM64), not the original source.
// GillaRip part 4: the inside "bowl" that fills a cut (Bowl), its rim loops (Loops), and the helpers.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static partial class GillaRip
{
    // Builds the flesh cap that closes the cut: the rim's loops are ear-clipped flat in the YZ plane,
    // refined, sunk into a shallow bowl, and turned into half.builtInside.
    // clock (when given) times the steps into half.laps[4..8].
    private static void Bowl(Shape s, List<ValueTuple<int, int>> rim, Source source, Half half, int sign, int seed, float handed, Stopwatch clock = null)
    {
        // closure (the build's <>c__DisplayClass50_0): clock, half, lapFrom, s, fine
        float lapFrom = clock != null ? (float)clock.Elapsed.TotalMilliseconds : 0f;
        float fine;

        // the build's <Bowl>g__Lap|0: time since the last lap into half.laps[i]
        float Lap(int i)
        {
            if (clock == null)
            {
                return 0f;
            }
            float now = (float)clock.Elapsed.TotalMilliseconds;
            half.laps[i] = now - lapFrom;
            lapFrom = now;
            return now;
        }

        List<List<int>> loops = Loops(s, rim, half);
        half.loops = loops.Count;
        if (loops.Count == 0)
        {
            Lap(4);
            return;
        }
        // biggest loop first (<Bowl>b__1)
        loops.Sort((a, b) => Mathf.Abs(Area(s, b)).CompareTo(Mathf.Abs(Area(s, a))));

        Shape bowl = new Shape();
        bowl.tris = new List<int>[] { new List<int>() };
        List<ValueTuple<Vector2, Vector2>> edges = new List<ValueTuple<Vector2, Vector2>>();
        List<List<int>> kept = new List<List<int>>();
        float back = (float)(-sign);

        foreach (List<int> loop in loops)
        {
            // a loop inside one already kept is a hole's edge: it's covered
            Vector3 first = s.at[loop[0]];
            bool inside = false;
            foreach (List<int> other in kept)
            {
                inside |= Inside(s, other, YZ(first));
            }
            if (inside)
            {
                half.covered++;
                continue;
            }
            if (Mathf.Abs(Area(s, loop)) < 1e-05f)
            {
                half.slivers++;
                continue;
            }
            kept.Add(loop);
            int start = bowl.at.Count;
            foreach (int index in loop)
            {
                bowl.at.Add(s.at[index]);
                bowl.faces.Add(Vector3.right * back);
                bowl.uv.Add(Vector2.zero);
                bowl.weights.Add(s.weights[index]);
            }
            int count = loop.Count;
            for (int i = 0; i < count; )
            {
                Vector3 a = bowl.at[start + i];
                i++;
                Vector3 b = bowl.at[start + i % loop.Count];
                edges.Add(new ValueTuple<Vector2, Vector2>(YZ(a), YZ(b)));
            }
            half.crossed += EarClip(bowl, start, count);
        }
        Lap(4);

        if (bowl.at.Count == 0)
        {
            // Nothing to fill: only the rim's middle and size are kept.
            Interlocked.Increment(ref NothingToFill);
            bool any = false;
            Vector2 middle = Vector2.zero;
            Vector2 spread = Vector2.zero;
            foreach (List<int> loop in loops)
            {
                foreach (int index in loop)
                {
                    Vector3 p = s.at[index];
                    if (any)
                    {
                        Vector2 lo = Vector2.Min(middle - spread, YZ(p));
                        Vector2 hi = Vector2.Max(middle + spread, YZ(p));
                        spread = (hi - lo) * 0.5f;
                        middle = lo + spread;
                    }
                    else
                    {
                        any = true;
                        middle = YZ(p);
                        spread = YZ(Vector3.zero) * 0.5f;
                    }
                }
            }
            half.middle = new Vector3(0f, middle.x, middle.y);
            half.across = Mathf.Max(spread.x, spread.y);
            return;
        }

        Flip(bowl);
        // seed 9 gets a coarser bowl
        fine = seed == 9 ? 0.06f : 0.016f;
        bowl.Refine((a, b) => (a - b).sqrMagnitude > fine * fine, 6);
        Flip(bowl);
        half.fleshPoints = bowl.at.Count;
        Lap(5);

        // How deep the bowl may sink in each 8 mm square: the shallowest skin triangle over it (only those under 0.12 deep).
        Dictionary<Vector2Int, float> limits = new Dictionary<Vector2Int, float>();
        List<int>[] skinTris = s.tris;
        for (int t = 0; t < skinTris.Length; t++)
        {
            List<int> tri = skinTris[t];
            for (int i = 0; i < tri.Count; i += 3)
            {
                Vector3 a = s.at[tri[i]];
                Vector3 b = s.at[tri[i + 1]];
                Vector3 c = s.at[tri[i + 2]];
                float depth = Mathf.Max(0f, Mathf.Min(Into(a, sign, seed), Mathf.Min(Into(b, sign, seed), Into(c, sign, seed))));
                if (depth > 0.12f)
                {
                    continue;
                }
                Vector2 lo = new Vector2(Mathf.Min(a.y, Mathf.Min(b.y, c.y)), Mathf.Min(a.z, Mathf.Min(b.z, c.z)));
                Vector2 hi = new Vector2(Mathf.Max(a.y, Mathf.Max(b.y, c.y)), Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
                Vector2Int from = SquareOf(lo);
                Vector2Int to = SquareOf(hi);
                for (int x = from.x; x <= to.x; x++)
                {
                    for (int y = from.y; y <= to.y; y++)
                    {
                        Vector2Int key = new Vector2Int(x, y);
                        float existing;
                        if (!limits.TryGetValue(key, out existing) || depth < existing)
                        {
                            limits[key] = depth;
                        }
                    }
                }
            }
        }
        Lap(6);

        bool isHead = source.name.EndsWith("Head");
        float[] depths = new float[bowl.at.Count];
        // the rim's edges in a 1 cm grid, so each point's nearest edge is found among a few
        RimGrid grid = new RimGrid(edges, 0.01f);
        for (int i = 0; i < bowl.at.Count; i++)
        {
            Vector3 p = bowl.at[i];
            float nearest = grid.Nearest(YZ(p));
            if (nearest < 1e-05f)
            {
                continue; // the rim itself stays put
            }
            float fade = Mathf.Exp(nearest / -0.012f);
            float lumps = GillaWounds.Lumps(new Vector3(p.y / 0.028f, p.z / 0.028f, seed * 1.7f / 0.028f));
            float sink = (1f - fade) * 0.006f * (lumps + 0.5f);
            float limit;
            bool has = limits.TryGetValue(SquareOf(YZ(p)), out limit);
            float d = has ? Mathf.Min(sink, limit * 0.75f) : sink;
            d = Math.Min(Math.Max(d, 0f), 0.006f);
            depths[i] = d / 0.006f;
            bowl.at[i] = new Vector3(d * sign + Line(p.y, p.z, seed), p.y, p.z);
        }
        Lap(7);

        // the bowl's middle and half-size in YZ
        Vector2 centre = YZ(bowl.at[0]);
        Vector2 extent = YZ(Vector3.zero) * 0.5f;
        foreach (Vector3 p in bowl.at)
        {
            Vector2 lo = Vector2.Min(centre - extent, YZ(p));
            Vector2 hi = Vector2.Max(centre + extent, YZ(p));
            extent = (hi - lo) * 0.5f;
            centre = lo + extent;
        }
        half.middle = new Vector3(0f, centre.x, centre.y);
        half.across = Mathf.Max(extent.x, extent.y);

        // every triangle faces back out of the cut
        Vector3 facing = Vector3.right * back;
        List<int> tris = bowl.tris[0];
        for (int i = 0; i < tris.Count; i += 3)
        {
            Vector3 a = bowl.at[tris[i]];
            Vector3 b = bowl.at[tris[i + 1]];
            Vector3 c = bowl.at[tris[i + 2]];
            if (Vector3.Dot(facing, Vector3.Cross(b - a, c - a)) * handed < 0f)
            {
                int t1 = tris[i + 1];
                int t2 = tris[i + 2];
                tris[i + 1] = t2;
                tris[i + 2] = t1;
            }
        }

        float headShift = isHead ? 0.3f : 0f;
        List<Vector2> uv = new List<Vector2>(bowl.at.Count);
        List<Vector4> second = new List<Vector4>(bowl.at.Count);
        List<Vector2> thirdShort = new List<Vector2>(bowl.at.Count);
        List<Vector3> fourth = new List<Vector3>(bowl.at.Count);
        Vector2 tag = new Vector2((sign > 0 ? 0.11f : 0.61f) + seed * 0.37f, seed * 0.73f + headShift);
        for (int i = 0; i < bowl.at.Count; i++)
        {
            uv.Add(tag);
            second.Add(new Vector4(half.middle.x, half.middle.y, half.middle.z, half.across));
            thirdShort.Add(new Vector2(depths[i] * 0.34f, 1f));
            fourth.Add(facing);
        }

        Built built = new Built();
        built.name = source.name + "_Inside";
        built.at = bowl.at;
        built.uv = uv;
        built.second = second;
        built.thirdShort = thirdShort;
        built.fourth = fourth;
        built.weights = bowl.weights.ToArray();
        built.binds = source.binds;
        built.tris = bowl.tris;
        built.workOutNormals = true;
        built.flipNormals = handed;
        half.builtInside = built;
        Lap(8);

        // the build's <Bowl>g__SquareOf|50_3: the 8 mm square a YZ point is in
        static Vector2Int SquareOf(Vector2 p)
        {
            return new Vector2Int((int)MathF.Floor(p.x / 0.008f), (int)MathF.Floor(p.y / 0.008f));
        }
    }

    private static Vector2 YZ(Vector3 p)
    {
        return new Vector2(p.y, p.z);
    }

    // Distance from p to the segment a-b.
    private static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        float abx = b.x - a.x;
        float aby = b.y - a.y;
        float len = abx * abx + aby * aby;
        float t = 0f;
        if (len > 1e-12f)
        {
            t = Math.Clamp(((p.x - a.x) * abx + (p.y - a.y) * aby) / len, 0f, 1f);
        }
        float dx = p.x - (a.x + abx * t);
        float dy = p.y - (a.y + aby * t);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // Joins the rim's edges into loops: points closer than 0.05 mm are welded, cycles are cut out as they close,
    // and the open pieces left are chained end to nearest start until none are left.
    private static List<List<int>> Loops(Shape s, List<ValueTuple<int, int>> rim, Half half)
    {
        // closure (the build's <>c__DisplayClass56_0): s, cells, onward
        Dictionary<Vector3Int, List<int>> cells = new Dictionary<Vector3Int, List<int>>();
        Dictionary<int, List<int>> onward = new Dictionary<int, List<int>>();
        HashSet<long> seen = new HashSet<long>();

        // <Loops>g__Point|0: the welded index for point v (0.2 mm cells, the 27 around it searched)
        int Point(int v)
        {
            Vector3 p = s.at[v];
            int cx = (int)MathF.Floor(p.x / 0.0002f);
            int cy = (int)MathF.Floor(p.y / 0.0002f);
            int cz = (int)MathF.Floor(p.z / 0.0002f);
            for (int dx = -1; dx != 2; dx++)
            {
                for (int dy = -1; dy != 2; dy++)
                {
                    for (int dz = -1; dz != 2; dz++)
                    {
                        List<int> list;
                        if (!cells.TryGetValue(new Vector3Int(cx + dx, cy + dy, cz + dz), out list))
                        {
                            continue;
                        }
                        foreach (int other in list)
                        {
                            if ((s.at[other] - p).sqrMagnitude < 2.4999998E-09f)
                            {
                                return other;
                            }
                        }
                    }
                }
            }
            Vector3Int cell = new Vector3Int(cx, cy, cz);
            List<int> own;
            if (!cells.TryGetValue(cell, out own))
            {
                own = new List<int>(1);
                cells[cell] = own;
            }
            own.Add(v);
            return v;
        }

        // <Loops>g__TakeEdge|1
        void TakeEdge(int a, int b)
        {
            onward[a].Remove(b);
            onward[b].Remove(a);
        }

        foreach (ValueTuple<int, int> edge in rim)
        {
            int a = Point(edge.Item1);
            int b = Point(edge.Item2);
            if (a == b)
            {
                continue;
            }
            long key = a < b ? (((long)a << 32) | (uint)b) : (((long)b << 32) | (uint)a);
            if (!seen.Add(key))
            {
                continue;
            }
            List<int> fromA;
            if (!onward.TryGetValue(a, out fromA))
            {
                fromA = new List<int>(2);
                onward[a] = fromA;
            }
            fromA.Add(b);
            List<int> fromB;
            if (!onward.TryGetValue(b, out fromB))
            {
                fromB = new List<int>(2);
                onward[b] = fromB;
            }
            fromB.Add(a);
        }

        List<List<int>> closed = new List<List<int>>();
        List<List<int>> open = new List<List<int>>();
        List<int> keys = new List<int>(onward.Keys);
        // odd-degree points first (<Loops>b__2), so open pieces start at their ends
        keys.Sort((x, y) => (onward[x].Count % 2 != 1 ? 1 : 0).CompareTo(onward[y].Count % 2 != 1 ? 1 : 0));
        foreach (int start in keys)
        {
            while (onward[start].Count > 0)
            {
                List<int> path = new List<int>();
                path.Add(start);
                Dictionary<int, int> where = new Dictionary<int, int>();
                where.Add(start, 0);
                int at = start;
                while (onward[at].Count > 0)
                {
                    int next = onward[at][onward[at].Count - 1];
                    TakeEdge(at, next);
                    int found;
                    if (where.TryGetValue(next, out found))
                    {
                        // the walk came back on itself: cut that cycle out
                        List<int> cycle = path.GetRange(found, path.Count - found);
                        if (cycle.Count >= 3)
                        {
                            closed.Add(cycle);
                        }
                        for (int k = found + 1; k < path.Count; k++)
                        {
                            where.Remove(path[k]);
                        }
                        path.RemoveRange(found + 1, path.Count - found - 1);
                    }
                    else
                    {
                        where[next] = path.Count;
                        path.Add(next);
                    }
                    at = next;
                }
                if (path.Count > 1)
                {
                    open.Add(path);
                }
            }
        }

        half.open = open.Count;
        while (open.Count > 0)
        {
            List<int> piece = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);
            Vector3 end = s.at[piece[piece.Count - 1]];
            Vector3 begin = s.at[piece[0]];
            int best = -1;
            if (open.Count >= 1)
            {
                // join onto the piece whose start is nearest this end, if nearer than closing on itself
                float bestDist = (end - begin).sqrMagnitude;
                for (int i = 0; i < open.Count; i++)
                {
                    float d = (end - s.at[open[i][0]]).sqrMagnitude;
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = i;
                    }
                }
            }
            if (best >= 0)
            {
                piece.AddRange(open[best]);
                open[best] = piece;
            }
            else if (piece.Count >= 3)
            {
                closed.Add(piece);
            }
        }
        return closed;
    }

    // Signed area of a loop in the YZ plane.
    private static float Area(Shape s, List<int> loop)
    {
        if (loop.Count < 1)
        {
            return 0f;
        }
        float sum = 0f;
        for (int i = 0; i < loop.Count; )
        {
            Vector3 a = s.at[loop[i]];
            i++;
            Vector3 b = s.at[loop[i % loop.Count]];
            sum += a.y * b.z - a.z * b.y;
        }
        return sum * 0.5f;
    }

    // Whether YZ point p is inside a loop (even-odd crossing test).
    private static bool Inside(Shape s, List<int> loop, Vector2 p)
    {
        bool inside = false;
        int j = loop.Count - 1;
        for (int i = 0; i < loop.Count; j = i, i++)
        {
            Vector3 a = s.at[loop[i]];
            Vector3 b = s.at[loop[j]];
            if ((a.z > p.y) == (b.z <= p.y) &&
                p.x < a.y + (p.y - a.z) * (b.y - a.y) / (b.z - a.z))
            {
                inside = !inside;
            }
        }
        return inside;
    }

    // The rim's edges bucketed in a square grid (at most 512 squares a side), for nearest-edge lookups.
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
            this.edges = edges;
            this.size = Math.Max(size, 0.0001f);
            seen = new int[edges.Count];
            if (edges.Count == 0)
            {
                start = new int[1];
                inSquare = new int[0];
                return;
            }
            x0 = float.MaxValue;
            y0 = float.MaxValue;
            Vector2 hi = new Vector2(-float.MaxValue, -float.MaxValue);
            foreach (ValueTuple<Vector2, Vector2> edge in edges)
            {
                Vector2 lo = Vector2.Min(new Vector2(x0, y0), Vector2.Min(edge.Item1, edge.Item2));
                x0 = lo.x;
                y0 = lo.y;
                hi = Vector2.Max(hi, Vector2.Max(edge.Item1, edge.Item2));
            }
            across = Math.Max(1, Math.Min((int)MathF.Floor((hi.x - x0) / this.size) + 1, 512));
            down = Math.Max(1, Math.Min((int)MathF.Floor((hi.y - y0) / this.size) + 1, 512));
            // a rim too big for 512 squares gets bigger squares
            this.size = Mathf.Max(this.size, Mathf.Max((hi.x - x0) / (across - 0.5f), (hi.y - y0) / (down - 0.5f)));

            // closure <>c__DisplayClass10_0: count, fill (+ this)
            int[] count = new int[across * down + 1];
            for (int e = 0; e < edges.Count; e++)
            {
                Span(e, sq => count[sq]++);
            }
            start = new int[across * down + 1];
            for (int i = 0; i < across * down; i++)
            {
                start[i + 1] = start[i] + count[i];
            }
            inSquare = new int[start[across * down]];
            int[] fill = new int[across * down];
            // closure <>c__DisplayClass10_1: e
            for (int e = 0; e < edges.Count; e++)
            {
                Span(e, sq => inSquare[start[sq] + fill[sq]++] = e);
            }
        }

        private int Col(float x)
        {
            return (int)MathF.Floor((x - x0) / size);
        }

        private int Row(float y)
        {
            return (int)MathF.Floor((y - y0) / size);
        }

        // Every square edge e's bounds cover.
        private void Span(int e, Action<int> each)
        {
            Vector2 a = edges[e].Item1;
            Vector2 b = edges[e].Item2;
            int c0 = Mathf.Clamp(Col(Mathf.Min(a.x, b.x)), 0, across - 1);
            int c1 = Mathf.Clamp(Col(Mathf.Max(a.x, b.x)), 0, across - 1);
            int r0 = Mathf.Clamp(Row(Mathf.Min(a.y, b.y)), 0, down - 1);
            int r1 = Mathf.Clamp(Row(Mathf.Max(a.y, b.y)), 0, down - 1);
            for (int r = r0; r <= r1; r++)
            {
                for (int c = c0; c <= c1; c++)
                {
                    each(r * across + c);
                }
            }
        }

        // The distance from p to the nearest edge (float.MaxValue when there are none), searched ring by ring
        // out from p's square until no unseen edge can be nearer.
        public float Nearest(Vector2 p)
        {
            if (edges.Count == 0)
            {
                return float.MaxValue;
            }
            look++;
            int pc = Col(p.x);
            int pr = Row(p.y);
            int reach = Math.Max(Math.Max(Math.Abs(pc), Math.Abs(across - 1 - pc)), Math.Max(Math.Abs(pr), Math.Abs(down - 1 - pr)));
            float best = float.MaxValue;
            for (int ring = 0; ring <= reach; ring++)
            {
                for (int r = pr - ring; r <= pr + ring; r++)
                {
                    if (r < 0 || r >= down)
                    {
                        continue;
                    }
                    // inner rows only visit the ring's two end squares
                    int step = (r != pr - ring && r != pr + ring && ring != 0) ? ring * 2 : 1;
                    for (int c = pc - ring; c <= pc + ring; c += step)
                    {
                        if (c < 0 || c >= across)
                        {
                            continue;
                        }
                        int sq = r * across + c;
                        for (int k = start[sq]; k < start[sq + 1]; k++)
                        {
                            int e = inSquare[k];
                            if (seen[e] == look)
                            {
                                continue;
                            }
                            seen[e] = look;
                            best = Mathf.Min(best, ToSegment(p, edges[e].Item1, edges[e].Item2));
                        }
                    }
                }
                if (best < (ring - 0.01f) * size)
                {
                    break;
                }
            }
            return best;
        }
    }
}
