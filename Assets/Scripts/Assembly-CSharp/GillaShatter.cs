// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's GillaShatter (rebuilt from its metadata: no method bodies survived): a part blown
// to bits (a blast, a crush) breaks into shards of itself, not into lumps. Its skin is baked where it is
// (Read, on the main thread), cut into `many` pieces along jagged seams (Split: a seeded, weighted
// Voronoi of its triangles, every piece one connected patch), and each piece is made a solid shard: its
// patch of skin outside, the same patch pushed in (`inward`) as its raw inside, and walls of meat round
// its edges (the flesh caps' material). The cutting runs on a worker thread; the shards are made when
// it's done (Pump, each frame: ShatterPump), thrown away from `from` with `push`, tumbling, and thud
// (thuds) as they land and go after a while (TornPiece). Seeded, so every headset throws the same.
//   outside: the materials the skin draws with (by submesh; null: that submesh isn't shattered);
//   notWith: colliders the shards don't hit (their body's, yours);
//   blood:   the blood (particles) that sprays from them;
//   patchAt, patchRadius: only the skin within that of there breaks (a radius of 0 or less: all of it).
// A shard keeps its own copies of what it's drawn with (GillaShardSet), the fur too (an ape's fur texture
// goes when the ape does), till the last shard of the set is gone.
// Practice makes a part's shards at once, still, under a transform (the warm-up draws them once so the
// first real shatter doesn't hitch).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class GillaShatter
{
    private const int MostAbout = 48; // (was 160: GillaGoreBudget culls shards past 48 anyway)        // shards lying about at once: the oldest go first
    private const int MostPieces = 24;
    private const float SprayEvery = 0.05f;
    private const float Weld = 1000f;         // positions this close (1 mm) are one point
    private const float Density = 1050f;      // kg a cubic metre (flesh)

    private static readonly List<GameObject> about = new List<GameObject>();
    private static float lastSpray = -10f;
    private static readonly List<(Job job, Task<List<Chunk>> work)> coming = new List<(Job, Task<List<Chunk>>)>();
    private static readonly ProfilerMarker ShatterMark = new ProfilerMarker("Gilla.Shatter");
    private static readonly ProfilerMarker MakeMark = new ProfilerMarker("Gilla.Shatter.Make");
    public static double BakeMs;
    public static double SplitMs;
    public static double BuildMs;
    public static double SprayMs;
    public static int IgnoredPairs;
    private static Mesh bakeInto;
    private static readonly List<Vector3> readAt = new List<Vector3>();
    private static readonly List<Vector3> readFaces = new List<Vector3>();
    private static readonly List<Vector2> readPhoto = new List<Vector2>();
    private static readonly List<int> readCorners = new List<int>();
    private static readonly Stack<Vector3[]> v3Spare = new Stack<Vector3[]>();
    private static readonly Stack<Vector2[]> v2Spare = new Stack<Vector2[]>();
    private static readonly Stack<int[]> allSpare = new Stack<int[]>();
    // A fur texture shards are drawn with: their own copy, and how many sets draw with it.
    private static readonly Dictionary<Texture2D, (Texture2D copy, int sets)> furs = new Dictionary<Texture2D, (Texture2D copy, int sets)>();
    private static readonly ConcurrentBag<Scratch> scratches = new ConcurrentBag<Scratch>();

    // The shards lying about now (oldest first).
    public static IReadOnlyList<GameObject> About
    {
        get { return about; }
    }

    // How many shards the last shatter made.
    public static int LastMade { get; private set; }

    // A shatter's still being cut.
    public static bool Pending
    {
        get { return coming.Count > 0; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        about.Clear();
        lastSpray = -10f;
        coming.Clear();
        BakeMs = SplitMs = BuildMs = SprayMs = 0;
        IgnoredPairs = 0;
        LastMade = 0;
        bakeInto = null;
        readAt.Clear();
        readFaces.Clear();
        readPhoto.Clear();
        readCorners.Clear();
        v3Spare.Clear();
        v2Spare.Clear();
        allSpare.Clear();
        furs.Clear();
        while (scratches.TryTake(out _))
        {
        }
    }

    // A shard's gone (GillaShard.OnDestroy).
    internal static void Forget(GameObject chunk)
    {
        about.Remove(chunk);
    }

    // The skin goes to shards (see the top). Nothing happens without a skin or a flesh material to cut
    // its inside with.
    public static void Part(SkinnedMeshRenderer skin, Material[] outside, Vector3 from, Vector3 push, int many, float inward, int seed, AudioClip[] thuds, Collider[] notWith, Material blood, Vector3 patchAt, float patchRadius)
    {
        ShatterMark.Begin();
        try
        {
            Job job = Read(skin, outside, from, push, many, inward, seed, thuds, notWith, patchAt, patchRadius);
            if (job == null)
            {
                return;
            }
            job.blood = blood;
            Task<List<Chunk>> work;
            try
            {
                work = Task.Run(() => Split(job));
            }
            catch (Exception e)
            {
                // No worker threads here: cut it now.
                Debug.LogWarning("[GillaShatter] cutting on the main thread: " + e.Message);
                work = Task.FromResult(Split(job));
            }
            coming.Add((job, work));
            ShatterPump.Ensure();
        }
        finally
        {
            ShatterMark.End();
        }
    }

    private static Job Read(SkinnedMeshRenderer skin, Material[] outside, Vector3 from, Vector3 push, int many, float inward, int seed, AudioClip[] thuds, Collider[] notWith, Vector3 patchAt, float patchRadius)
    {
        if (skin == null || skin.sharedMesh == null)
        {
            return null;
        }
        Material flesh = Dismemberment.Flesh;
        if (flesh == null)
        {
            return null;
        }
        if (outside == null || outside.Length == 0)
        {
            outside = skin.sharedMaterials;
        }
        Stopwatch clock = Stopwatch.StartNew();
        if (bakeInto == null)
        {
            bakeInto = new Mesh();
            bakeInto.name = "GillaShatter.Bake";
            bakeInto.MarkDynamic();
        }
        // as it's drawn, its size and all (useScale false: placed by the skin's position and turn alone,
        // below). With true the shards came out at the skin's unscaled size (an ape's 0.56), toward its feet.
        skin.BakeMesh(bakeInto, false);
        bakeInto.GetVertices(readAt);
        bakeInto.GetNormals(readFaces);
        bakeInto.GetUVs(0, readPhoto);
        int n = readAt.Count;
        if (n < 3)
        {
            return null;
        }
        Transform t = skin.transform;
        Matrix4x4 toWorld = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
        Vector3[] P = Rent(v3Spare, n);
        Vector3[] N = Rent(v3Spare, n);
        Vector2[] uv = Rent(v2Spare, n);
        bool hasFaces = readFaces.Count == n;
        bool hasPhoto = readPhoto.Count == n;
        for (int i = 0; i < n; i++)
        {
            P[i] = toWorld.MultiplyPoint3x4(readAt[i]);
            N[i] = hasFaces ? toWorld.MultiplyVector(readFaces[i]).normalized : Vector3.up;
            uv[i] = hasPhoto ? readPhoto[i] : Vector2.zero;
        }
        // The triangles that break, four ints each (three corners and the submesh).
        int subs = Mathf.Min(bakeInto.subMeshCount, outside.Length);
        int total = 0;
        for (int s = 0; s < subs; s++)
        {
            if (outside[s] != null)
            {
                total += (int)bakeInto.GetIndexCount(s) / 3;
            }
        }
        int[] all = Rent(allSpare, Mathf.Max(total, 1) * 4);
        int tris = 0;
        float r2 = patchRadius * patchRadius;
        for (int s = 0; s < subs; s++)
        {
            if (outside[s] == null)
            {
                continue;
            }
            bakeInto.GetTriangles(readCorners, s);
            for (int k = 0; k + 2 < readCorners.Count; k += 3)
            {
                int a = readCorners[k];
                int b = readCorners[k + 1];
                int c = readCorners[k + 2];
                if (patchRadius > 0f)
                {
                    Vector3 mid = (P[a] + P[b] + P[c]) * (1f / 3f);
                    if ((mid - patchAt).sqrMagnitude > r2)
                    {
                        continue;
                    }
                }
                all[tris * 4] = a;
                all[tris * 4 + 1] = b;
                all[tris * 4 + 2] = c;
                all[tris * 4 + 3] = s;
                tris++;
            }
        }
        if (tris == 0)
        {
            Keep(v3Spare, P);
            Keep(v3Spare, N);
            Keep(v2Spare, uv);
            Keep(allSpare, all);
            return null;
        }
        Job job = new Job
        {
            P = P,
            N = N,
            uv = uv,
            all = all,
            verts = n,
            tris = tris,
            subs = subs,
            from = from,
            push = push,
            patchAt = patchAt,
            patchRadius = patchRadius,
            inward = Mathf.Max(inward, 0.004f),
            many = Mathf.Clamp(many, 1, MostPieces),
            seed = seed,
            name = skin.name,
            outside = outside,
            flesh = flesh,
            thuds = thuds,
            notWith = notWith,
        };
        BakeMs = clock.Elapsed.TotalMilliseconds;
        return job;
    }

    // An array of at least n from the spares, or a new one.
    private static T[] Rent<T>(Stack<T[]> spare, int n)
    {
        while (spare.Count > 0)
        {
            T[] a = spare.Pop();
            if (a != null && a.Length >= n)
            {
                return a;
            }
        }
        return new T[Mathf.NextPowerOfTwo(Mathf.Max(n, 64))];
    }

    private static void Keep<T>(Stack<T[]> spare, T[] a)
    {
        if (a != null && spare.Count < 8)
        {
            spare.Push(a);
        }
    }

    private static void GiveBack(Job job)
    {
        Keep(v3Spare, job.P);
        Keep(v3Spare, job.N);
        Keep(v2Spare, job.uv);
        Keep(allSpare, job.all);
        job.P = null;
        job.N = null;
        job.uv = null;
        job.all = null;
    }

    // The skin's shards made now, still (kinematic, no lifetime), under `under`: what the warm-up draws.
    public static List<GameObject> Practice(SkinnedMeshRenderer skin, Material[] outside, Transform under)
    {
        List<GameObject> made = new List<GameObject>();
        Vector3 at = skin != null ? skin.bounds.center : Vector3.zero;
        Job job = Read(skin, outside, at, Vector3.zero, 4, 0.02f, 1, null, null, Vector3.zero, 0f);
        if (job == null)
        {
            return made;
        }
        try
        {
            job.still = true;
            job.under = under;
            Make(job, Split(job));
            if (job.made != null)
            {
                made.AddRange(job.made);
            }
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            GiveBack(job);
        }
        return made;
    }

    // The set's own copies of the skin's materials (the fur's texture its own too).
    private static Material[] Copies(Job job, GillaShardSet set)
    {
        Material[] mine = new Material[job.outside.Length];
        for (int i = 0; i < mine.Length; i++)
        {
            Material m = job.outside[i];
            if (m == null)
            {
                continue;
            }
            Material copy = new Material(m);
            copy.name = m.name + " (shards)";
            Texture2D fur = m.mainTexture as Texture2D;
            if (fur != null && fur.name.StartsWith("Gilla_Fur_", StringComparison.Ordinal))
            {
                copy.mainTexture = Own(fur, set);
            }
            set.own.Add(copy);
            mine[i] = copy;
        }
        return mine;
    }

    // The set draws with this fur: a copy that stays till no set does (the ape's own goes with the ape).
    private static Texture Own(Texture2D fur, GillaShardSet set)
    {
        (Texture2D copy, int sets) entry;
        if (furs.TryGetValue(fur, out entry) && entry.copy != null)
        {
            furs[fur] = (entry.copy, entry.sets + 1);
            set.furs.Add(fur);
            return entry.copy;
        }
        Texture2D made = null;
        try
        {
            made = fur.isReadable ? UnityEngine.Object.Instantiate(fur) : null;
        }
        catch (Exception)
        {
            made = null;
        }
        if (made == null)
        {
            return fur;
        }
        made.name = fur.name + " (shards)";
        furs[fur] = (made, 1);
        set.furs.Add(fur);
        return made;
    }

    // A set's let go of a fur (GillaShardSet.OnDestroy).
    internal static void Release(Texture2D fur)
    {
        if ((object)fur == null)
        {
            return;
        }
        (Texture2D copy, int sets) entry;
        if (!furs.TryGetValue(fur, out entry))
        {
            return;
        }
        if (entry.sets > 1)
        {
            furs[fur] = (entry.copy, entry.sets - 1);
            return;
        }
        furs.Remove(fur);
        if (entry.copy != null)
        {
            UnityEngine.Object.Destroy(entry.copy);
        }
    }

    private static Mesh MeshOf(Job job, Chunk c)
    {
        Mesh m = new Mesh();
        m.name = job.name + " shard";
        m.SetVertices(c.verts);
        m.SetNormals(c.norms);
        m.SetUVs(0, c.uvs);
        int used = 0;
        for (int s = 0; s < c.subs.Length; s++)
        {
            if (c.subs[s] != null && c.subs[s].Count > 0)
            {
                used++;
            }
        }
        m.subMeshCount = used + 1;
        int at = 0;
        for (int s = 0; s < c.subs.Length; s++)
        {
            if (c.subs[s] != null && c.subs[s].Count > 0)
            {
                m.SetTriangles(c.subs[s], at++, false);
            }
        }
        m.SetTriangles(c.meat, at, false);
        m.RecalculateBounds();
        return m;
    }

    // Its submeshes' materials, in MeshOf's order: the skin's it uses, then the meat.
    private static Material[] MaterialsOf(Job job, Chunk c, Material[] mine)
    {
        List<Material> mats = new List<Material>(c.subs.Length + 1);
        for (int s = 0; s < c.subs.Length; s++)
        {
            if (c.subs[s] != null && c.subs[s].Count > 0)
            {
                mats.Add(mine != null && s < mine.Length && mine[s] != null ? mine[s] : job.flesh);
            }
        }
        mats.Add(job.flesh);
        return mats.ToArray();
    }

    // Each frame: the shatters that are cut are made (one a frame).
    internal static void Pump()
    {
        for (int i = 0; i < coming.Count; i++)
        {
            (Job job, Task<List<Chunk>> work) w = coming[i];
            if (!w.work.IsCompleted)
            {
                continue;
            }
            coming.RemoveAt(i);
            try
            {
                if (w.work.IsFaulted)
                {
                    Debug.LogException(w.work.Exception != null ? (Exception)w.work.Exception.GetBaseException() : new Exception("shatter failed"));
                }
                else
                {
                    Make(w.job, w.work.Result);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                GiveBack(w.job);
            }
            return;
        }
    }

    private static List<Chunk> Split(Job job)
    {
        Stopwatch clock = Stopwatch.StartNew();
        Scratch s;
        if (!scratches.TryTake(out s))
        {
            s = new Scratch();
        }
        try
        {
            return Split(job, s);
        }
        finally
        {
            scratches.Add(s);
            SplitMs = clock.Elapsed.TotalMilliseconds;
        }
    }

    private static List<Chunk> Split(Job job, Scratch s)
    {
        Vector3[] P = job.P;
        Vector3[] N = job.N;
        Vector2[] uv0 = job.uv;
        int[] all = job.all;
        int n = job.verts;
        int t = job.tris;
        s.Ready(n, t);
        System.Random rng = new System.Random(job.seed * 7919 + 17);

        // Welded points (a seam in the UVs is one point), and their smooth normals for the inside.
        s.keys.Clear();
        for (int i = 0; i < n; i++)
        {
            Vector3 p = P[i];
            Vector3Int key = new Vector3Int(Mathf.RoundToInt(p.x * Weld), Mathf.RoundToInt(p.y * Weld), Mathf.RoundToInt(p.z * Weld));
            int w;
            if (!s.keys.TryGetValue(key, out w))
            {
                w = i;
                s.keys[key] = i;
                s.backs[i] = Vector3.zero;
            }
            s.weld[i] = w;
            s.backs[w] += N[i];
        }
        for (int i = 0; i < n; i++)
        {
            if (s.weld[i] == i)
            {
                Vector3 b = s.backs[i];
                s.backs[i] = b.sqrMagnitude > 1e-12f ? b.normalized : Vector3.up;
            }
        }

        // The triangles' middles, and who's next to whom across each edge.
        Vector3 mean = Vector3.zero;
        s.byEdge.Clear();
        for (int k = 0; k < t; k++)
        {
            int a = all[k * 4];
            int b = all[k * 4 + 1];
            int c = all[k * 4 + 2];
            Vector3 mid = (P[a] + P[b] + P[c]) * (1f / 3f);
            s.mids[k] = mid;
            mean += mid;
            Vector3 f = Vector3.Cross(P[b] - P[a], P[c] - P[a]);
            s.faces[k] = f.sqrMagnitude > 1e-14f ? f.normalized : N[a];
            for (int e = 0; e < 3; e++)
            {
                s.near[k * 3 + e] = -1;
            }
        }
        mean /= t;
        for (int k = 0; k < t; k++)
        {
            for (int e = 0; e < 3; e++)
            {
                int u = s.weld[all[k * 4 + e]];
                int v = s.weld[all[k * 4 + (e + 1) % 3]];
                if (u == v)
                {
                    continue;
                }
                long key = Edge(u, v);
                int other;
                if (s.byEdge.TryGetValue(key, out other))
                {
                    int o = other / 3;
                    if (o != k && s.near[other] < 0)
                    {
                        s.near[k * 3 + e] = o;
                        s.near[other] = k;
                    }
                }
                else
                {
                    s.byEdge[key] = k * 3 + e;
                }
            }
        }

        // Where the pieces grow from: spread out over the skin, each with its own size.
        int many = Mathf.Clamp(job.many, 1, Mathf.Max(1, t / 4));
        s.seeds.Clear();
        s.seeds.Add(rng.Next(t));
        while (s.seeds.Count < many)
        {
            int best = -1;
            float bestD = -1f;
            for (int tries = 0; tries < 12; tries++)
            {
                int cand = rng.Next(t);
                float d = float.MaxValue;
                for (int j = 0; j < s.seeds.Count; j++)
                {
                    d = Mathf.Min(d, (s.mids[cand] - s.mids[s.seeds[j]]).sqrMagnitude);
                }
                if (d > bestD)
                {
                    bestD = d;
                    best = cand;
                }
            }
            s.seeds.Add(best);
        }
        float[] weight = new float[many];
        for (int j = 0; j < many; j++)
        {
            weight[j] = 0.75f + (float)rng.NextDouble() * 0.6f;
        }
        Vector3 phase = new Vector3((float)rng.NextDouble() * 6.28f, (float)rng.NextDouble() * 6.28f, (float)rng.NextDouble() * 6.28f);
        Vector3 axis = Along(s.mids, t, mean);
        float lo = float.MaxValue;
        float hi = float.MinValue;
        for (int k = 0; k < t; k++)
        {
            float d = Vector3.Dot(s.mids[k] - mean, axis);
            lo = Mathf.Min(lo, d);
            hi = Mathf.Max(hi, d);
        }
        float span = Mathf.Max(hi - lo, 0.01f);
        float wave = 6.28f * 2.5f / span;
        float jag = span / Mathf.Sqrt(many) * 0.35f;

        // Each triangle to its nearest seed (weighted, its seams made jagged)...
        for (int k = 0; k < t; k++)
        {
            Vector3 q = s.mids[k];
            float wob = Mathf.Sin(q.x * wave + phase.x) * Mathf.Sin(q.y * wave + phase.y) * Mathf.Sin(q.z * wave + phase.z) * jag;
            int bestSeed = 0;
            float bestD = float.MaxValue;
            for (int j = 0; j < many; j++)
            {
                float d = (q - s.mids[s.seeds[j]]).magnitude * weight[j] + wob * ((j & 1) == 0 ? 1f : -1f);
                if (d < bestD)
                {
                    bestD = d;
                    bestSeed = j;
                }
            }
            s.of[k] = bestSeed;
            s.parent[k] = k;
        }
        // ...and every piece one connected patch: what's joined across an edge with the same seed.
        for (int k = 0; k < t; k++)
        {
            for (int e = 0; e < 3; e++)
            {
                int o = s.near[k * 3 + e];
                if (o >= 0 && s.of[o] == s.of[k])
                {
                    Join(s.parent, k, o);
                }
            }
        }
        // Crumbs (a patch of a triangle or two) go in with a neighbour.
        int crumb = Mathf.Max(3, t / (many * 8));
        for (int pass = 0; pass < 3; pass++)
        {
            Count(s, t);
            bool moved = false;
            for (int k = 0; k < t; k++)
            {
                int r = Root(s.parent, k);
                if (s.used[r] >= crumb)
                {
                    continue;
                }
                for (int e = 0; e < 3; e++)
                {
                    int o = s.near[k * 3 + e];
                    if (o < 0)
                    {
                        continue;
                    }
                    int ro = Root(s.parent, o);
                    if (ro != r)
                    {
                        Join(s.parent, r, ro);
                        moved = true;
                        break;
                    }
                }
            }
            if (!moved)
            {
                break;
            }
        }

        // The pieces' triangles.
        s.groups.Clear();
        s.bySub.Clear();
        for (int k = 0; k < t; k++)
        {
            int r = Root(s.parent, k);
            List<int> g;
            if (!s.bySub.TryGetValue(r, out g))
            {
                g = s.Take();
                s.bySub[r] = g;
                s.groups.Add(g);
            }
            g.Add(k);
        }

        List<Chunk> chunks = new List<Chunk>(s.groups.Count);
        float thickAll = job.inward;
        for (int gi = 0; gi < s.groups.Count; gi++)
        {
            List<int> g = s.groups[gi];
            Chunk c = Piece(job, s, g, thickAll, rng);
            if (c != null)
            {
                chunks.Add(c);
            }
            s.Give(g);
        }
        s.groups.Clear();
        s.bySub.Clear();
        return chunks;
    }

    // One piece: its skin, its inside (the skin pushed in) and the walls between them round its edge.
    private static Chunk Piece(Job job, Scratch s, List<int> g, float thick, System.Random rng)
    {
        Vector3[] P = job.P;
        Vector3[] N = job.N;
        Vector2[] uv0 = job.uv;
        int[] all = job.all;
        Vector3 centre = Vector3.zero;
        for (int i = 0; i < g.Count; i++)
        {
            centre += s.mids[g[i]];
        }
        centre /= g.Count;
        float radius = 0f;
        for (int i = 0; i < g.Count; i++)
        {
            radius = Mathf.Max(radius, (s.mids[g[i]] - centre).magnitude);
        }
        // A thin piece (a sliver) isn't pushed in further than a third of its size.
        bool thin = radius < thick * 3f;
        float inward = thin ? Mathf.Max(radius * 0.33f, 0.002f) : thick;

        s.outer.Clear();
        s.inner.Clear();
        s.verts.Clear();
        s.norms.Clear();
        s.uvs.Clear();
        s.meat.Clear();
        List<int>[] subs = new List<int>[job.subs];
        for (int i = 0; i < g.Count; i++)
        {
            int k = g[i];
            int sub = all[k * 4 + 3];
            if (subs[sub] == null)
            {
                subs[sub] = new List<int>();
            }
            int a = all[k * 4];
            int b = all[k * 4 + 1];
            int c = all[k * 4 + 2];
            subs[sub].Add(Outer(s, a, P, N, uv0, centre));
            subs[sub].Add(Outer(s, b, P, N, uv0, centre));
            subs[sub].Add(Outer(s, c, P, N, uv0, centre));
            int ia = Inner(s, a, P, inward, centre);
            int ib = Inner(s, b, P, inward, centre);
            int ic = Inner(s, c, P, inward, centre);
            s.meat.Add(ia);
            s.meat.Add(ic);
            s.meat.Add(ib);
        }
        // The walls: every edge of the piece with nothing of the piece across it.
        int root = Root(s.parent, g[0]);
        for (int i = 0; i < g.Count; i++)
        {
            int k = g[i];
            for (int e = 0; e < 3; e++)
            {
                int o = s.near[k * 3 + e];
                if (o >= 0 && Root(s.parent, o) == root)
                {
                    continue;
                }
                int u = all[k * 4 + e];
                int v = all[k * 4 + (e + 1) % 3];
                Side(s, u, v, P, s.mids[k], inward, centre);
            }
        }
        if (s.verts.Count < 4)
        {
            return null;
        }
        Chunk ch = new Chunk();
        ch.centre = centre;
        ch.verts = new List<Vector3>(s.verts);
        ch.norms = new List<Vector3>(s.norms);
        ch.uvs = new List<Vector2>(s.uvs);
        ch.subs = subs;
        ch.meat = new List<int>(s.meat);
        Vector3 low = Vector3.positiveInfinity;
        Vector3 high = Vector3.negativeInfinity;
        for (int i = 0; i < ch.verts.Count; i++)
        {
            low = Vector3.Min(low, ch.verts[i]);
            high = Vector3.Max(high, ch.verts[i]);
        }
        ch.low = low;
        ch.high = high;
        ch.size = (high - low).magnitude;
        ch.volume = Mathf.Abs(Volume(ch.verts, subs, ch.meat));
        Vector3 away = centre - job.from;
        if (away.sqrMagnitude < 1e-6f)
        {
            away = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble(), (float)rng.NextDouble() - 0.5f);
        }
        away.Normalize();
        Vector3 jitter = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
        float speed = 1.5f + (float)rng.NextDouble() * 3f;
        ch.velocity = job.push * (0.6f + (float)rng.NextDouble() * 0.6f) + (away + jitter * 0.6f) * speed + Vector3.up * ((float)rng.NextDouble() * 1.5f);
        ch.spin = jitter.normalized * (4f + (float)rng.NextDouble() * 10f);
        ch.life = 10f + (float)rng.NextDouble() * 6f;
        return ch;
    }

    private static int Outer(Scratch s, int i, Vector3[] P, Vector3[] N, Vector2[] uv0, Vector3 centre)
    {
        int at;
        if (s.outer.TryGetValue(i, out at))
        {
            return at;
        }
        at = s.verts.Count;
        s.verts.Add(P[i] - centre);
        s.norms.Add(N[i]);
        s.uvs.Add(uv0[i]);
        s.outer[i] = at;
        return at;
    }

    // The inside's point under a skin point (one for all the skin points welded there, so it's whole).
    private static int Inner(Scratch s, int i, Vector3[] P, float inward, Vector3 centre)
    {
        int w = s.weld[i];
        int at;
        if (s.inner.TryGetValue(w, out at))
        {
            return at;
        }
        at = s.verts.Count;
        Vector3 q = In(s, i, P, inward);
        s.verts.Add(q - centre);
        s.norms.Add(-s.backs[w]);
        s.uvs.Add(Meat(q));
        s.inner[w] = at;
        return at;
    }

    private static Vector3 In(Scratch s, int i, Vector3[] P, float inward)
    {
        return P[i] - s.backs[s.weld[i]] * inward;
    }

    // A wall between the skin's edge u-v and the inside's, facing out of the piece (away from mid).
    private static void Side(Scratch s, int u, int v, Vector3[] P, Vector3 mid, float inward, Vector3 centre)
    {
        Vector3 ou = P[u];
        Vector3 ov = P[v];
        Vector3 iu = In(s, u, P, inward);
        Vector3 iv = In(s, v, P, inward);
        Vector3 edgeMid = (ou + ov) * 0.5f;
        Vector3 outWay = edgeMid - mid;
        Vector3 along = ov - ou;
        outWay -= along * (Vector3.Dot(outWay, along) / Mathf.Max(along.sqrMagnitude, 1e-12f));
        if (outWay.sqrMagnitude < 1e-12f)
        {
            return;
        }
        outWay.Normalize();
        int a = Corner(s, ou, outWay, centre);
        int b = Corner(s, ov, outWay, centre);
        int c = Corner(s, iv, outWay, centre);
        int d = Corner(s, iu, outWay, centre);
        // Unity's front faces: cross(B - A, C - A) faces the viewer.
        bool keep = Vector3.Dot(Vector3.Cross(ov - ou, iv - ou), outWay) > 0f;
        if (keep)
        {
            s.meat.Add(a);
            s.meat.Add(b);
            s.meat.Add(c);
            s.meat.Add(a);
            s.meat.Add(c);
            s.meat.Add(d);
        }
        else
        {
            s.meat.Add(a);
            s.meat.Add(c);
            s.meat.Add(b);
            s.meat.Add(a);
            s.meat.Add(d);
            s.meat.Add(c);
        }
    }

    private static int Corner(Scratch s, Vector3 q, Vector3 normal, Vector3 centre)
    {
        int at = s.verts.Count;
        s.verts.Add(q - centre);
        s.norms.Add(normal);
        s.uvs.Add(Meat(q));
        return at;
    }

    // The meat's texture coordinates: from where it is (world), a few repeats a metre.
    private static Vector2 Meat(Vector3 q)
    {
        return new Vector2(q.x * 7f + q.z * 3f, q.y * 7f - q.z * 2f);
    }

    private static long Edge(int a, int b)
    {
        return a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
    }

    private static int Root(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }
        return x;
    }

    private static void Join(int[] parent, int a, int b)
    {
        int ra = Root(parent, a);
        int rb = Root(parent, b);
        if (ra != rb)
        {
            parent[rb] = ra;
        }
    }

    private static void Count(Scratch s, int t)
    {
        for (int k = 0; k < t; k++)
        {
            s.used[k] = 0;
        }
        for (int k = 0; k < t; k++)
        {
            s.used[Root(s.parent, k)]++;
        }
    }

    // A closed piece's volume (the sum of its triangles' tetrahedra from its middle).
    private static float Volume(List<Vector3> at, List<int>[] subs, List<int> rest)
    {
        float sum = 0f;
        void Add(List<int> tris)
        {
            if (tris == null)
            {
                return;
            }
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                sum += Vector3.Dot(at[tris[i]], Vector3.Cross(at[tris[i + 1]], at[tris[i + 2]])) / 6f;
            }
        }
        for (int s = 0; s < subs.Length; s++)
        {
            Add(subs[s]);
        }
        Add(rest);
        return sum;
    }

    // The way the points lie longest (a few rounds of power iteration on their spread).
    private static Vector3 Along(Vector3[] at, int n, Vector3 mean)
    {
        float xx = 0f, xy = 0f, xz = 0f, yy = 0f, yz = 0f, zz = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = at[i] - mean;
            xx += d.x * d.x;
            xy += d.x * d.y;
            xz += d.x * d.z;
            yy += d.y * d.y;
            yz += d.y * d.z;
            zz += d.z * d.z;
        }
        Vector3 v = new Vector3(0.577f, 0.577f, 0.577f);
        for (int r = 0; r < 8; r++)
        {
            Vector3 w = new Vector3(xx * v.x + xy * v.y + xz * v.z, xy * v.x + yy * v.y + yz * v.z, xz * v.x + yz * v.y + zz * v.z);
            if (w.sqrMagnitude < 1e-20f)
            {
                return Vector3.up;
            }
            v = w.normalized;
        }
        return v;
    }

    private static void Make(Job job, List<Chunk> chunks)
    {
        if (chunks == null || chunks.Count == 0)
        {
            LastMade = 0;
            return;
        }
        MakeMark.Begin();
        Stopwatch clock = Stopwatch.StartNew();
        try
        {
            chunks.Sort((x, y) => y.size.CompareTo(x.size));
            GameObject holder = new GameObject("Shards_" + job.name);
            if (job.still && job.under != null)
            {
                holder.transform.SetParent(job.under, false);
            }
            GillaShardSet set = holder.AddComponent<GillaShardSet>();
            job.set = set;
            job.mine = Copies(job, set);
            job.made = new List<GameObject>(chunks.Count);
            TornPiece lead = null;
            int layer = 2;
            for (int i = 0; i < chunks.Count; i++)
            {
                Chunk c = chunks[i];
                GameObject go = new GameObject(job.name + "_Shard" + i);
                go.layer = layer;
                if (job.still && job.under != null)
                {
                    go.transform.SetParent(job.under, true);
                }
                go.transform.position = c.centre;
                Mesh mesh = MeshOf(job, c);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = MaterialsOf(job, c, job.mine);
                BoxCollider box = go.AddComponent<BoxCollider>();
                Bounds b = mesh.bounds;
                box.center = b.center;
                box.size = Vector3.Max(b.size * 0.85f, Vector3.one * 0.01f);
                Rigidbody rb = go.AddComponent<Rigidbody>();
                rb.mass = Mathf.Clamp(c.volume * Density, 0.03f, 2f);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.maxAngularVelocity = 30f;
                if (job.still)
                {
                    rb.isKinematic = true;
                }
                else
                {
                    rb.linearVelocity = c.velocity;
                    rb.angularVelocity = c.spin;
                }
                if (job.notWith != null)
                {
                    for (int j = 0; j < job.notWith.Length; j++)
                    {
                        Collider other = job.notWith[j];
                        if (other == null)
                        {
                            continue;
                        }
                        Physics.IgnoreCollision(box, other);
                        IgnoredPairs++;
                    }
                }
                GillaShard shard = go.AddComponent<GillaShard>();
                shard.mesh = mesh;
                shard.set = set;
                shard.thrown = c.velocity;
                shard.madeFrame = Time.frameCount;
                set.alive++;
                if (!job.still)
                {
                    TornPiece tp = go.AddComponent<TornPiece>();
                    tp.dropSounds = job.thuds;
                    tp.life = c.life;
                    tp.minSpeed = 1.2f;
                    tp.thudsOn = lead;
                    if (lead == null)
                    {
                        lead = tp;
                    }
                    GillaDoor.OutOfSlabs(go.transform, mr.bounds, rb);
                    about.Add(go);
                }
                job.made.Add(go);
            }
            // The shards of one part don't knock each other about (they're made touching).
            for (int i = 0; i < job.made.Count; i++)
            {
                Collider a = job.made[i].GetComponent<Collider>();
                for (int j = i + 1; j < job.made.Count && a != null; j++)
                {
                    Collider b = job.made[j].GetComponent<Collider>();
                    if (b != null)
                    {
                        Physics.IgnoreCollision(a, b);
                        IgnoredPairs++;
                    }
                }
            }
            LastMade = chunks.Count;
            // Too many lying about: the oldest go.
            while (about.Count > MostAbout)
            {
                GameObject old = about[0];
                about.RemoveAt(0);
                if (old != null)
                {
                    UnityEngine.Object.Destroy(old);
                }
            }
            BuildMs = clock.Elapsed.TotalMilliseconds;
            if (!job.still)
            {
                Spray(job, chunks);
            }
        }
        finally
        {
            MakeMark.End();
        }
    }

    // Blood from where it broke, out the ways the biggest shards go.
    private static void Spray(Job job, List<Chunk> chunks)
    {
        if (job.blood == null || Time.time - lastSpray < SprayEvery)
        {
            return;
        }
        lastSpray = Time.time;
        Stopwatch clock = Stopwatch.StartNew();
        int most = Mathf.Min(3, chunks.Count);
        for (int i = 0; i < most; i++)
        {
            Chunk c = chunks[i];
            Vector3 dir = c.velocity.sqrMagnitude > 1e-4f ? c.velocity.normalized : Vector3.up;
            Blood.Burst(c.centre, dir, job.blood, i == 0 ? 0.8f : 0.45f);
        }
        SprayMs = clock.Elapsed.TotalMilliseconds;
    }

    private sealed class Job
    {
        public Vector3[] P;
        public Vector3[] N;
        public Vector2[] uv;
        public int[] all;
        public int verts;
        public int tris;
        public int subs;
        public Vector3 from;
        public Vector3 push;
        public Vector3 patchAt;
        public float patchRadius;
        public float inward;
        public int many;
        public int seed;
        public string name;
        public Material[] outside;
        public Material flesh;
        public Material blood;
        public AudioClip[] thuds;
        public Collider[] notWith;
        public List<GameObject> made;
        public GillaShardSet set;
        public Material[] mine;
        public bool still;
        public Transform under;
    }

    private sealed class Chunk
    {
        public Vector3 centre;
        public Vector3 velocity;
        public Vector3 spin;
        public Vector3 low;
        public Vector3 high;
        public List<Vector3> verts;
        public List<Vector3> norms;
        public List<Vector2> uvs;
        public List<int>[] subs;
        public List<int> meat;
        public float size;
        public float life;
        public float volume;
    }

    // A worker's room to cut in (kept, so each shatter doesn't make it all again).
    private sealed class Scratch
    {
        public int[] weld = new int[0];
        public int[] of = new int[0];
        public int[] parent = new int[0];
        public Vector3[] faces = new Vector3[0];
        public Vector3[] backs = new Vector3[0];
        public int[] near = new int[0];
        public readonly Dictionary<Vector3Int, int> keys = new Dictionary<Vector3Int, int>();
        public Vector3[] mids = new Vector3[0];
        public readonly List<int> seeds = new List<int>();
        public readonly Dictionary<long, int> byEdge = new Dictionary<long, int>();
        public int[] used = new int[0];
        public readonly List<List<int>> groups = new List<List<int>>();
        public readonly Stack<List<int>> spare = new Stack<List<int>>();
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> norms = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> meat = new List<int>();
        public readonly Dictionary<int, int> outer = new Dictionary<int, int>();
        public readonly Dictionary<int, int> inner = new Dictionary<int, int>();
        public readonly Dictionary<int, List<int>> bySub = new Dictionary<int, List<int>>();

        // Room for n points and t triangles.
        public void Ready(int n, int t)
        {
            if (weld.Length < n)
            {
                int m = Pow2(n);
                weld = new int[m];
                backs = new Vector3[m];
            }
            if (of.Length < t)
            {
                int m = Pow2(t);
                of = new int[m];
                parent = new int[m];
                faces = new Vector3[m];
                mids = new Vector3[m];
                used = new int[m];
                near = new int[m * 3];
            }
        }

        // (Worker threads: no engine calls.)
        private static int Pow2(int n)
        {
            int m = 64;
            while (m < n)
            {
                m <<= 1;
            }
            return m;
        }

        public List<int> Take()
        {
            if (spare.Count > 0)
            {
                List<int> l = spare.Pop();
                l.Clear();
                return l;
            }
            return new List<int>();
        }

        public void Give(List<int> l)
        {
            if (l != null && spare.Count < 64)
            {
                l.Clear();
                spare.Push(l);
            }
        }
    }
}
