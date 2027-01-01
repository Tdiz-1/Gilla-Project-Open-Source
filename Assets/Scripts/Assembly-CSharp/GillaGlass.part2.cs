// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaGlass : MonoBehaviour
{
    public GillaGlass()
    {
        shardCount = 10;
        slowTo = 0.75f;
        runSpeed = 2.5f;
        regrow = 10f;
        shardReach = 0.3f;
        shardOpacity = 0.35f;
        fade = -1f;
        dressings = new List<GillaGlassDressing>();
        built = new Print[0];
        LastBreak = "";
    }

    static GillaGlass()
    {
        FadeId = Shader.PropertyToID("_Fade");
        panes = new Dictionary<int, GillaGlass>();
        shardMats = new Dictionary<ValueTuple<Material, float>, Material>();
        notShards = -1;
        ColorId = Shader.PropertyToID("_BaseColor");
    }

    private void Piece(Shard s, Vector2[] poly, Vector3 c, Vector3 u, Vector3 w, float depth, Vector2 hit, Vector3 push, Vector3 side)
    {
        int n = poly.Length;
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < n; i++)
        {
            sum += poly[i];
        }
        Vector2 mid = sum / n;
        List<Vector3> verts = new List<Vector3>(n * 6);
        List<Vector3> normals = new List<Vector3>(n * 6);
        List<int> tris = new List<int>(n * 12);
        Vector2 min = Vector2.positiveInfinity;
        Vector2 max = Vector2.negativeInfinity;
        for (int i = 0; i < n; i++)
        {
            Vector2 p = poly[i] - mid;
            verts.Add(new Vector3(p.x, p.y, depth));
            normals.Add(Vector3.forward);
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        for (int i = 0; i < n; i++)
        {
            Vector2 p = poly[i] - mid;
            verts.Add(new Vector3(p.x, p.y, -depth));
            normals.Add(Vector3.back);
        }
        for (int i = 2; i < n; i++)
        {
            tris.Add(0);
            tris.Add(i - 1);
            tris.Add(i);
            tris.Add(n);
            tris.Add(n + i);
            tris.Add(n + i - 1);
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1 == n) ? 0 : i + 1;
            Vector2 a = poly[i] - mid;
            Vector2 b = poly[j] - mid;
            Vector2 e = b - a;
            float len = e.magnitude;
            Vector3 normal = len > 1e-05f ? new Vector3(e.y / len, -e.x / len, 0f) : Vector3.zero;
            int baseIndex = verts.Count;
            verts.Add(new Vector3(a.x, a.y, depth));
            verts.Add(new Vector3(a.x, a.y, -depth));
            verts.Add(new Vector3(b.x, b.y, -depth));
            verts.Add(new Vector3(b.x, b.y, depth));
            for (int k = 0; k < 4; k++)
            {
                normals.Add(normal);
            }
            tris.Add(baseIndex);
            tris.Add(baseIndex + 1);
            tris.Add(baseIndex + 2);
            tris.Add(baseIndex);
            tris.Add(baseIndex + 2);
            tris.Add(baseIndex + 3);
        }
        s.mesh.Clear();
        s.mesh.SetVertices(verts);
        s.mesh.SetNormals(normals);
        s.mesh.SetTriangles(tris, 0);
        s.mesh.RecalculateBounds();
        // The prints (frost) cut to the same outline, laid just off whichever face they sit on.
        if (s.pm != null)
        {
            for (int i = 0; i < s.pm.Length && built != null && i < built.Length && i < s.pr.Length; i++)
            {
                Face(s.pm[i], s.pr[i], built[i], poly, mid, depth);
            }
        }
        Quaternion rotation = transform.rotation;
        Vector3 position = c + u * mid.x + w * mid.y;
        s.t.SetPositionAndRotation(position, rotation);
        s.t.localScale = Vector3.one;
        s.r.SetPropertyBlock(null);
        s.box.center = new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, 0f);
        Vector2 size = Vector2.Max((max - min) * 0.8f, new Vector2(0.01f, 0.01f));
        s.box.size = new Vector3(size.x, size.y, depth + depth + 0.006f);
        s.t.gameObject.SetActive(true);
        s.body.position = position;
        s.body.rotation = rotation;
        Vector2 d = mid - hit;
        Vector3 away = u * d.x + w * d.y;
        float awayLen = away.magnitude;
        Vector3 dir = awayLen > 1e-05f ? away / awayLen : Vector3.zero;
        float a1 = UnityEngine.Random.Range(0.35f, 0.75f);
        float a2 = UnityEngine.Random.Range(0.2f, 1f);
        float a3 = UnityEngine.Random.Range(0.3f, 1.2f);
        Vector3 jitter = UnityEngine.Random.insideUnitSphere;
        float near = 1f / (d.magnitude + d.magnitude + 1f);
        s.body.linearVelocity = push * ((near + 0.5f) * a1) + dir * a2 + side * ((near + 0.4f) * a3) + jitter * 0.25f;
        // Small pieces (near the hit) spin hardest.
        s.body.angularVelocity = UnityEngine.Random.insideUnitSphere * 12f * Mathf.Min(1f, 0.4f / Mathf.Max(d.magnitude, 0.01f));
    }

    // One print cut to a shard's outline: a flat polygon just in front of (or behind) the shard, uvs from the
    // print's map of the pane, wound to face the way the print did.
    private void Face(Mesh m, MeshRenderer r, Print p, Vector2[] poly, Vector2 mid, float depth)
    {
        int n = poly.Length;
        Vector3[] verts = new Vector3[n];
        Vector2[] uvs = new Vector2[n];
        Vector3[] normals = new Vector3[n];
        float z = p.front ? depth + 0.0015f : -0.0015f - depth;
        for (int i = 0; i < n; i++)
        {
            Vector2 q = poly[i] - mid;
            verts[i] = new Vector3(q.x, q.y, z);
            uvs[i] = p.o + p.a * poly[i].x + p.b * poly[i].y;
            normals[i] = p.flip ? Vector3.back : Vector3.forward;
        }
        int[] tris = new int[n * 3 - 6];
        for (int k = 0; k < n - 2; k++)
        {
            tris[k * 3] = 0;
            if (p.flip)
            {
                tris[k * 3 + 1] = k + 2;
                tris[k * 3 + 2] = k + 1;
            }
            else
            {
                tris[k * 3 + 1] = k + 1;
                tris[k * 3 + 2] = k + 2;
            }
        }
        m.Clear();
        m.vertices = verts;
        m.uv = uvs;
        m.normals = normals;
        m.triangles = tris;
        m.RecalculateBounds();
        r.SetPropertyBlock(null);
    }

    private void EnsureShards(int count)
    {
        List<Print> list = Prints();
        if (shards != null && shards.Length >= count && built != null && list.Count == built.Length)
        {
            return;
        }
        DropShards();
        built = list.ToArray();
        Material mat = ShardMaterial(glass.sharedMaterial, shardOpacity);
        shards = new Shard[count];
        for (int i = 0; i < count; i++)
        {
            GameObject go = new GameObject(name + " shard " + i.ToString());
            go.layer = 2;
            go.SetActive(false);
            MirrorSurface.Loose(go);
            Mesh mesh = new Mesh();
            mesh.name = "Glass shard";
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.excludeLayers = notShards;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.excludeLayers = notShards;
            Shard shard = new Shard();
            shard.t = go.transform;
            shard.mesh = mesh;
            shard.r = renderer;
            shard.body = rb;
            shard.box = box;
            if (built.Length > 0)
            {
                shard.pm = new Mesh[built.Length];
                shard.pr = new MeshRenderer[built.Length];
                for (int j = 0; j < built.Length; j++)
                {
                    GameObject frost = new GameObject("frost " + j.ToString());
                    frost.layer = go.layer;
                    frost.transform.SetParent(go.transform, false);
                    shard.pm[j] = new Mesh();
                    shard.pm[j].name = "Glass shard frost";
                    frost.AddComponent<MeshFilter>().sharedMesh = shard.pm[j];
                    shard.pr[j] = frost.AddComponent<MeshRenderer>();
                    shard.pr[j].sharedMaterial = built[j].mat;
                    shard.pr[j].shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            shards[i] = shard;
        }
    }

    private static Material ShardMaterial(Material pane, float opacity)
    {
        if (pane == null)
        {
            return null;
        }
        Material mat;
        if (shardMats.TryGetValue((pane, opacity), out mat) && mat != null)
        {
            return mat;
        }
        mat = new Material(pane);
        mat.name = pane.name + " (shards)";
        if (mat.HasProperty("_BaseColor"))
        {
            Color col = mat.GetColor("_BaseColor");
            col.a = Mathf.Clamp01(col.a * opacity);
            mat.SetColor("_BaseColor", col);
        }
        if (mat.HasProperty("_Smoothness"))
        {
            mat.SetFloat("_Smoothness", Mathf.Min(mat.GetFloat("_Smoothness"), 0.45f));
        }
        if (mat.HasProperty("_Cull"))
        {
            mat.SetFloat("_Cull", 0f);
        }
        shardMats[(pane, opacity)] = mat;
        return mat;
    }
}
