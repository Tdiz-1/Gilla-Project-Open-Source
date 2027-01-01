// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL + ARM64), not the original source.
// GillaRip's queue and cache of cuts (Prepare / Cut / Begin / IsReady / Forget / Drop), the meshes made from
// a cut (Make), the rip line (Line / Into) and the skin weights of new points (Mix).
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class GillaRip
{
    internal static Mesh Make(Built b)
    {
        MeshMark.Begin();
        Mesh mesh = new Mesh();
        mesh.name = b.name;
        if (b.at.Count >= 65001)
        {
            mesh.indexFormat = IndexFormat.UInt32;
        }
        mesh.SetVertices(b.at);
        if (b.normals != null)
        {
            mesh.SetNormals(b.normals);
        }
        mesh.SetUVs(0, b.uv);
        if (b.second != null)
        {
            mesh.SetUVs(1, b.second);
        }
        if (b.secondShort != null)
        {
            mesh.SetUVs(1, b.secondShort);
        }
        if (b.third != null)
        {
            mesh.SetUVs(2, b.third);
        }
        if (b.thirdShort != null)
        {
            mesh.SetUVs(2, b.thirdShort);
        }
        if (b.fourth != null)
        {
            mesh.SetUVs(3, b.fourth);
        }
        if (b.workOutNormals)
        {
            FleshChannels(mesh);
        }
        if (b.weights != null)
        {
            mesh.boneWeights = b.weights;
            mesh.bindposes = b.binds;
        }
        mesh.subMeshCount = b.tris.Length;
        for (int i = 0; i < b.tris.Length; i++)
        {
            mesh.SetTriangles(b.tris[i], i);
        }
        if (b.workOutNormals)
        {
            mesh.RecalculateNormals();
            if (b.flipNormals < 0f)
            {
                Vector3[] normals = mesh.normals;
                for (int i = 0; i < normals.Length; i++)
                {
                    normals[i] = -normals[i];
                }
                mesh.normals = normals;
            }
        }
        mesh.RecalculateBounds();
        MeshMark.End();
        return mesh;
    }

    // The two channels Gilla/ApeWounded's flesh reads that a mesh may lack (UV4, UV5): zeroed if missing.
    public static void FleshChannels(Mesh m)
    {
        if (m == null)
        {
            return;
        }
        int n = m.vertexCount;
        if (!m.HasVertexAttribute(VertexAttribute.TexCoord4))
        {
            m.SetUVs(4, new List<Vector2>(new Vector2[n]));
        }
        if (!m.HasVertexAttribute(VertexAttribute.TexCoord5))
        {
            m.SetUVs(5, new List<Vector3>(new Vector3[n]));
        }
    }

    // Whether any of these materials draws a cut's flesh (the Gilla/GoreCrater shader).
    public static bool DrawsFlesh(Material[] mats)
    {
        if (mats == null)
        {
            return false;
        }
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat != null && mat.shader != null && mat.shader.name == "Gilla/GoreCrater")
            {
                return true;
            }
        }
        return false;
    }

    private static Source Read(Mesh m)
    {
        Source src = new Source();
        src.name = m.name;
        src.at = m.vertices;
        src.faces = m.normals;
        src.uv = m.uv;
        src.weights = m.boneWeights;
        src.binds = m.bindposes;
        src.tris = new int[m.subMeshCount][];
        for (int i = 0; i < src.tris.Length; i++)
        {
            src.tris[i] = m.GetTriangles(i);
        }
        return src;
    }

    // Work queued one after another on the pool (the prepared cuts and bone shapes).
    private static Task<T> Next<T>(Func<T> work)
    {
        Task<T> t = queue.ContinueWith(_ => work(), TaskScheduler.Default);
        queue = t;
        return t;
    }

    // Queues the prepared middle cuts of a body's torso and head (and every cosmetic suit's), and the
    // bone shapes of the gore pieces, so a tear later is quick.
    public static void Prepare(Dismemberment body)
    {
        if (body == null)
        {
            return;
        }
        SkinnedMeshRenderer[] renderers = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer r = renderers[i];
            if (r.sharedMesh != null && (r.name.EndsWith("Torso") || r.name.EndsWith("Head")))
            {
                PrepareMesh(r.sharedMesh);
            }
        }
        CosmeticCatalog catalog = CosmeticCatalog.Get();
        if (catalog != null && catalog.cosmetics != null)
        {
            for (int i = 0; i < catalog.cosmetics.Length; i++)
            {
                CosmeticCatalog.Entry entry = catalog.cosmetics[i];
                if (entry == null || entry.prefab == null)
                {
                    continue;
                }
                CosmeticSkin skin = entry.prefab.GetComponentInChildren<CosmeticSkin>(true);
                if (skin == null || skin.suitMeshes == null || skin.suitPieces == null)
                {
                    continue;
                }
                for (int k = 0; k < skin.suitMeshes.Length && k < skin.suitPieces.Length; k++)
                {
                    Mesh mesh = skin.suitMeshes[k];
                    if (mesh != null && mesh.isReadable && skin.suitPieces[k] != null
                        && (skin.suitPieces[k].EndsWith("Torso") || skin.suitPieces[k].EndsWith("Head")))
                    {
                        PrepareMesh(mesh);
                    }
                }
            }
        }
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore == null || gore.pieces == null)
        {
            return;
        }
        for (int i = 0; i < gore.pieces.Length; i++)
        {
            GillaGoreAssets.Piece piece = gore.pieces[i];
            if (piece != null && piece.mesh != null && piece.material == gore.bone
                && piece.section != GoreSection.ArmL && piece.section != GoreSection.ArmR)
            {
                PrepareShape(piece.mesh);
            }
        }
    }

    // Both sides of all three seeds' middle cut of a mesh, queued once.
    private static void PrepareMesh(Mesh mesh)
    {
        Source source = null;
        for (int tear = 0; tear < 3; tear++)
        {
            int[] sides = new int[] { 1, -1 };
            for (int j = 0; j < sides.Length; j++)
            {
                int side = sides[j];
                ValueTuple<string, int, int> key = (mesh.name, side, tear);
                if (cuts.ContainsKey(key))
                {
                    continue;
                }
                if (source == null)
                {
                    source = Read(mesh);
                }
                Source src = source;
                int t = tear;
                cuts[key] = Next(() => Work(src, side, t));
            }
        }
    }

    public static bool Ready
    {
        get { return queue.IsCompleted; }
    }

    // A seed whose prepared cuts are all done (any of them, at random), else 0.
    public static int PickSeed()
    {
        List<int> ready = new List<int>(3);
        for (int seed = 0; seed < 3; seed++)
        {
            bool any = false;
            bool all = true;
            foreach (KeyValuePair<ValueTuple<string, int, int>, Task<Half>> kv in cuts)
            {
                if (kv.Key.Item3 != seed || kv.Key.Item1.IndexOf('|') >= 0)
                {
                    continue;
                }
                all &= kv.Value.IsCompleted;
                any = true;
            }
            if (all && any)
            {
                ready.Add(seed);
            }
        }
        if (ready.Count < 1)
        {
            return 0;
        }
        return ready[UnityEngine.Random.Range(0, ready.Count)];
    }

    // Makes one more of the done cuts' meshes on the main thread (skin, then flesh, cut by cut).
    public static void MakeOneMore()
    {
        if (made >= cuts.Count * 2)
        {
            return;
        }
        int i = 0;
        foreach (KeyValuePair<ValueTuple<string, int, int>, Task<Half>> kv in cuts)
        {
            Task<Half> task = kv.Value;
            if (!task.IsCompleted || task.IsFaulted)
            {
                continue;
            }
            if (i++ < made / 2)
            {
                continue;
            }
            Half half = task.Result;
            if ((made & 1) == 0)
            {
                if (half.skin == null)
                {
                    Debug.LogWarning("[GillaRip] no skin for " + kv.Key.ToString());
                }
            }
            else if (half.inside == null)
            {
                Debug.LogWarning("[GillaRip] no flesh for " + kv.Key.ToString());
            }
            made++;
            break;
        }
    }

    private static void PrepareShape(Mesh m)
    {
        Vector3[] at;
        Vector3[] faces;
        int[] corners;
        Bounds bounds;
        if (GillaWounds.WillShape(m, out at, out faces, out corners, out bounds))
        {
            Next(() => GillaWounds.Shaped(m, at, faces, corners, bounds));
        }
    }

    // The rip line's x at (y, z): two octaves of lumps (seed 9, a saw's: one fine, small octave).
    public static float Line(float y, float z, int seed)
    {
        float s = seed * 3.7f;
        if (seed == 9)
        {
            return (GillaWounds.Lumps(new Vector3(y / 0.011f, z / 0.011f, s / 0.011f)) - 0.5f) * 0.002f;
        }
        float a = GillaWounds.Lumps(new Vector3(y / 0.06f, z / 0.06f, s / 0.06f));
        float b = GillaWounds.Lumps(new Vector3(y / 0.017f, z / 0.017f, s / 0.017f) + Vector3.one * 9.1f);
        return (a - 0.5f) * 0.012f + (b - 0.5f) * 0.006f;
    }

    // How far p is past the rip line on the kept side (sign).
    public static float Into(Vector3 p, int sign, int seed)
    {
        return (p.x - Line(p.y, p.z, seed)) * sign;
    }

    // Blends two skin weights (t: how much of b), as the cut's new points get theirs.
    internal static BoneWeight MixWeights(BoneWeight a, BoneWeight b, float t)
    {
        return Mix(a, b, t);
    }

    private static BoneWeight Mix(BoneWeight a, BoneWeight b, float t)
    {
        Span<int> bone = stackalloc int[8];
        Span<float> much = stackalloc float[8];
        float u = 1f - t;
        int n = 0;
        float w0 = u * a.weight0;
        if (w0 > 0f)
        {
            bone[0] = a.boneIndex0;
            much[0] = w0;
            n = 1;
        }
        n = AddBone(bone, much, n, a.boneIndex1, u * a.weight1);
        n = AddBone(bone, much, n, a.boneIndex2, u * a.weight2);
        n = AddBone(bone, much, n, a.boneIndex3, u * a.weight3);
        n = AddBone(bone, much, n, b.boneIndex0, b.weight0 * t);
        n = AddBone(bone, much, n, b.boneIndex1, b.weight1 * t);
        n = AddBone(bone, much, n, b.boneIndex2, b.weight2 * t);
        n = AddBone(bone, much, n, b.boneIndex3, b.weight3 * t);
        if (n < 1)
        {
            return a;
        }
        // Heaviest first.
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (much[j] > much[i])
                {
                    float tw = much[i]; much[i] = much[j]; much[j] = tw;
                    int tb = bone[i]; bone[i] = bone[j]; bone[j] = tb;
                }
            }
        }
        int keep = Math.Min(n, 4);
        float sum = 0f;
        for (int i = 0; i < keep; i++)
        {
            sum += much[i];
        }
        if (sum <= 0f)
        {
            return a;
        }
        BoneWeight r = new BoneWeight();
        r.boneIndex0 = bone[0];
        r.weight0 = much[0] / sum;
        if (keep > 1)
        {
            r.boneIndex1 = bone[1];
            r.weight1 = much[1] / sum;
        }
        if (keep > 2)
        {
            r.boneIndex2 = bone[2];
            r.weight2 = much[2] / sum;
        }
        if (keep > 3)
        {
            r.boneIndex3 = bone[3];
            r.weight3 = much[3] / sum;
        }
        return r;
    }

    private static int AddBone(Span<int> bone, Span<float> much, int n, int which, float how)
    {
        if (how <= 0f)
        {
            return n;
        }
        for (int i = 0; i < n; i++)
        {
            if (bone[i] == which)
            {
                much[i] += how;
                return n;
            }
        }
        bone[n] = which;
        much[n] = how;
        return n + 1;
    }

    // Whether a mesh can be ripped (readable, skinned).
    public static bool Cuttable(Mesh m)
    {
        if (m == null || !m.isReadable)
        {
            return false;
        }
        return m.HasVertexAttribute(VertexAttribute.BlendIndices);
    }

    public static Half Cut(Mesh source, int sign, int seed)
    {
        return Cut(source, sign, seed, Along.Middle);
    }

    // One side (sign) of a mesh cut along the plane: the cached cut, or worked out now (waited on).
    public static Half Cut(Mesh source, int sign, int seed, Along along)
    {
        CutMark.Begin();
        try
        {
            ValueTuple<string, int, int> key = (source.name + along.Key, sign, seed);
            Task<Half> task;
            if (!cuts.TryGetValue(key, out task))
            {
                Source read = Read(source);
                task = GillaThreads.Run(() => Work(read, sign, seed, along));
                cuts[key] = task;
            }
            return task.Result;
        }
        finally
        {
            CutMark.End();
        }
    }

    // Both sides of the mesh along the plane start being cut on a worker thread (drop: no longer wanted).
    public static void Begin(Mesh source, int seed, Along along, CancellationToken drop = default(CancellationToken))
    {
        Source r = null;
        int[] sides = new int[] { 1, -1 };
        for (int i = 0; i < sides.Length; i++)
        {
            int side = sides[i];
            ValueTuple<string, int, int> key = (source.name + along.Key, side, seed);
            if (cuts.ContainsKey(key))
            {
                continue;
            }
            if (r == null)
            {
                r = Read(source);
            }
            Source src = r;
            cuts[key] = GillaThreads.Run(() => Work(src, side, seed, along), drop);
        }
    }

    // Both sides along the plane are begun and done.
    public static bool IsReady(Mesh source, int seed, Along along)
    {
        int[] sides = new int[] { 1, -1 };
        for (int i = 0; i < sides.Length; i++)
        {
            Task<Half> task;
            if (!cuts.TryGetValue((source.name + along.Key, sides[i], seed), out task) || !task.IsCompleted)
            {
                return false;
            }
        }
        return true;
    }

    // The cuts along the plane aren't wanted any more (the prepared middle ones are kept).
    public static void Forget(Mesh source, int seed, Along along)
    {
        if (along.IsMiddle)
        {
            return;
        }
        int[] sides = new int[] { 1, -1 };
        for (int i = 0; i < sides.Length; i++)
        {
            cuts.Remove((source.name + along.Key, sides[i], seed));
        }
    }

    // Every cut of a seed is dropped, and the meshes made from the done ones destroyed.
    public static void Drop(int seed)
    {
        List<ValueTuple<string, int, int>> keys = new List<ValueTuple<string, int, int>>();
        foreach (KeyValuePair<ValueTuple<string, int, int>, Task<Half>> kv in cuts)
        {
            if (kv.Key.Item3 == seed)
            {
                keys.Add(kv.Key);
            }
        }
        foreach (ValueTuple<string, int, int> key in keys)
        {
            Task<Half> task = cuts[key];
            cuts.Remove(key);
            if (task != null && task.Status == TaskStatus.RanToCompletion && task.Result != null)
            {
                task.Result.Gone();
            }
        }
    }
}
