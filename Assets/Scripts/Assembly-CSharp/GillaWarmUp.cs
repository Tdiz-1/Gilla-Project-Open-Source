// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// GillaWarmUp: at load, draws a tiny speck of every material the scene (and the prefabs it can spawn) will draw,
// once per way it is drawn (lightmapped or not, mirrored or not, per vertex layout), in front of the camera for
// a few frames, so the GPU programs are built before play instead of hitching in play. It also tears, rips and
// saws a practice ape (GillaWarmUp.part2.cs) and draws copies of the LIV lens and the mirror (GillaWarmUp.Build.cs).
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

public partial class GillaWarmUp : MonoBehaviour
{
    private static readonly Quaternion Tilt = Quaternion.Euler(31f, 37f, 17f);

    public int Specks { get; private set; }
    public long PracticeMs { get; private set; }

    private Mesh little;
    private Mesh panel;
    private Mesh ripSkin;
    private readonly Dictionary<int, Mesh> dusts = new Dictionary<int, Mesh>();
    private readonly List<ParticleSystemVertexStream> streams = new List<ParticleSystemVertexStream>();
    private Material ripMat;
    private Material fleshMat;
    private Material boneMat;
    private Material[] unhurtMats;
    private readonly List<Mesh> baked = new List<Mesh>();

    public static readonly HashSet<string> Warmed = new HashSet<string>();

    private Light lamp;
    private Volume dread;
    private int frame;

    private readonly HashSet<(Material, bool)> seen = new HashSet<(Material, bool)>();
    private readonly HashSet<(Material, int, bool, bool)> kinds = new HashSet<(Material, int, bool, bool)>();
    private readonly Dictionary<Mesh, int> channels = new Dictionary<Mesh, int>();
    private readonly List<Mesh> cutting = new List<Mesh>();

    private static GillaWarmUp drawing;
    private static bool practising;

    // How a material is drawn by a renderer: its shader, the kind of renderer, and the mesh's vertex layout.
    public static string Signature(Renderer r, Material m)
    {
        Mesh mesh = null;
        if (r != null)
        {
            if (r is MeshRenderer)
            {
                if (r.TryGetComponent<MeshFilter>(out MeshFilter filter))
                {
                    mesh = filter.sharedMesh;
                }
            }
            else if (r is ParticleSystemRenderer p)
            {
                mesh = p.mesh;
            }
            else if (r is SkinnedMeshRenderer s)
            {
                mesh = s.sharedMesh;
            }
        }
        StringBuilder sb = new StringBuilder();
        sb.Append(m != null && m.shader != null ? m.shader.name : "-");
        // RECOVERY: unsure — the build picks one of the three tags by the renderer's type; which one a null or
        // other renderer gets is not certain ("|mesh" taken here).
        sb.Append(r is SkinnedMeshRenderer ? "|skinned" : r is ParticleSystemRenderer ? "|particles" : "|mesh");
        if (mesh != null)
        {
            foreach (VertexAttributeDescriptor d in mesh.GetVertexAttributes())
            {
                sb.Append('|').Append(d.attribute).Append(':').Append(d.format).Append('x').Append(d.dimension).Append('@').Append(d.stream);
            }
        }
        return sb.ToString();
    }

    public static bool Working => drawing != null || practising;

    // RECOVERY: unsure — the build's Fresh() resets the statics; the attribute isn't kept in the dump, so it's
    // taken to run at load like the project's other resets.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Fresh()
    {
        drawing = null;
        practising = false;
    }

    public static GillaWarmUp Run()
    {
        GameObject go = new GameObject("GillaWarmUp");
        GillaWarmUp warm = go.AddComponent<GillaWarmUp>();
        drawing = warm;
        practising = false;
        warm.Make();
        return warm;
    }

    private void Make()
    {
        List<Renderer> renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.InstanceID).ToList();
        foreach (GameObject go in Prefabs())
        {
            if (go != null)
            {
                renderers.AddRange(go.GetComponentsInChildren<Renderer>(true));
            }
        }
        AddSpecks(renderers);
        foreach (Material m in Others())
        {
            if (m != null && seen.Add((m, false)))
            {
                Speck(null, new[] { m }, null, false);
            }
        }
        foreach (GillaToast toast in Object.FindObjectsByType<GillaToast>(FindObjectsSortMode.InstanceID))
        {
            Material mat = toast.material;
            if (mat != null && seen.Add((mat, false)))
            {
                Speck(Panel(), new[] { mat }, null, false);
            }
        }
        GillaWaterSim.WarmUp();
        Stopwatch sw = Stopwatch.StartNew();
        Practice();
        PracticeMs = sw.ElapsedMilliseconds;
        Sounds();
        transform.localScale = Vector3.one * 0.0001f;
        Warmed.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                Warmed.Add(Signature(r, m));
            }
        }
        GameObject lampGo = new GameObject("Lamp");
        lamp = lampGo.AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.type = LightType.Point;
        lamp.range = 1f;
        lamp.intensity = 0.01f;
        lamp.shadows = LightShadows.None;
        lamp.renderMode = LightRenderMode.ForcePixel;
        lamp.enabled = false;
        VolumeProfile profile = GillaContent.ScaleFogGroup<VolumeProfile>("DreadPost");
        if (profile != null)
        {
            GameObject dreadGo = new GameObject("Dread");
            dread = dreadGo.AddComponent<Volume>();
            dread.transform.SetParent(transform, false);
            dread.isGlobal = true;
            dread.sharedProfile = profile;
            dread.priority = 100f;
            dread.enabled = false;
        }
        LensCopies();
    }

    // A speck for each renderer drawing a material in a way not seen yet (smallest meshes first).
    private void AddSpecks(IEnumerable<Renderer> all)
    {
        foreach ((Renderer r, Mesh mesh) in all.Where(r => r != null).Select(r => (r, MeshOf(r))).OrderBy(x => x.Item2 != null ? x.Item2.vertexCount : 0))
        {
            bool lightmapped = r.lightmapIndex >= 0 && r.lightmapIndex < LightmapSettings.lightmaps.Length;
            bool mirrored = r is MeshRenderer && !r.isPartOfStaticBatch && r.localToWorldMatrix.determinant < 0f;
            Material[] mats = r.sharedMaterials.Where(m => m != null).ToArray();
            int ch = Channels(mesh, channels);
            bool any = false;
            foreach (Material m in mats)
            {
                any |= seen.Add((m, lightmapped)) | kinds.Add((m, ch, lightmapped, mirrored));
            }
            if (any)
            {
                Speck(mesh, mats, r, lightmapped, mirrored);
            }
        }
    }

    // A hash of the mesh's vertex layout, kept per mesh.
    private static int Channels(Mesh mesh, Dictionary<Mesh, int> known)
    {
        if (mesh == null)
        {
            return 0;
        }
        if (known.TryGetValue(mesh, out int h))
        {
            return h;
        }
        h = 17;
        foreach (VertexAttributeDescriptor d in mesh.GetVertexAttributes())
        {
            unchecked
            {
                h = h * 31 + ((int)d.attribute | ((int)d.format << 8) | (d.dimension << 16) | (d.stream << 24));
            }
        }
        known[mesh] = h;
        return h;
    }

    private Mesh MeshOf(Renderer r)
    {
        if (r == null)
        {
            return null;
        }
        if (r is SkinnedMeshRenderer s)
        {
            return s.sharedMesh;
        }
        if (r is ParticleSystemRenderer p)
        {
            if (p.renderMode == ParticleSystemRenderMode.None)
            {
                return null;
            }
            return Dust(p);
        }
        if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out MeshFilter filter))
        {
            return filter.sharedMesh;
        }
        return null;
    }

    private void Speck(Mesh mesh, Material[] mats, Renderer like, bool lightmapped, bool mirrored = false)
    {
        GameObject go = new GameObject("Speck");
        go.transform.SetParent(transform, false);
        if (mirrored)
        {
            go.transform.localScale = new Vector3(-1f, 1f, 1f);
        }
        if (like != null)
        {
            go.layer = like.gameObject.layer;
        }
        go.AddComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : Little();
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = mats;
        if (like != null)
        {
            renderer.shadowCastingMode = like.shadowCastingMode;
            if (lightmapped)
            {
                renderer.lightmapIndex = like.lightmapIndex;
                renderer.lightmapScaleOffset = like.lightmapScaleOffset;
            }
        }
        Specks++;
    }

    // One triangle with normals, tangents, colours and uvs.
    private Mesh Little()
    {
        if (little != null)
        {
            return little;
        }
        little = new Mesh();
        little.name = "GillaWarmUp";
        little.SetVertices(new[] { Vector3.zero, Vector3.up, Vector3.right });
        little.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back });
        little.SetTangents(new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f) });
        little.SetColors(new[] { Color.clear, Color.clear, Color.clear });
        little.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.right });
        little.SetTriangles(new[] { 0, 1, 2 }, 0);
        return little;
    }

    // One triangle for the toasts' panels.
    private Mesh Panel()
    {
        if (panel != null)
        {
            return panel;
        }
        panel = new Mesh();
        panel.name = "GillaWarmUpPanel";
        panel.SetVertices(new[] { Vector3.zero, Vector3.up, Vector3.right });
        panel.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.right });
        panel.SetTriangles(new[] { 0, 1, 2 }, 0);
        panel.RecalculateBounds();
        return panel;
    }

    // A triangle with the vertex layout the particle system's active streams give (one per layout).
    private Mesh Dust(ParticleSystemRenderer p)
    {
        streams.Clear();
        p.GetActiveVertexStreams(streams);
        int flags = 0;
        int uv = 0;
        foreach (ParticleSystemVertexStream s in streams)
        {
            int v = (int)s;
            if (v == 0)
            {
                continue;
            }
            if (v == 1 || v == 2)
            {
                flags |= v;
            }
            else if (v == 3)
            {
                flags |= 4;
            }
            else
            {
                uv += Numbers(s);
            }
        }
        if (uv >= 33)
        {
            return null;
        }
        int key = flags | (uv << 3);
        if (dusts.TryGetValue(key, out Mesh known) && known != null)
        {
            return known;
        }
        List<VertexAttributeDescriptor> descs = new List<VertexAttributeDescriptor>();
        descs.Add(new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0));
        if ((flags & 1) != 0)
        {
            descs.Add(new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 0));
        }
        if ((flags & 2) != 0)
        {
            descs.Add(new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4, 0));
        }
        if ((flags & 4) != 0)
        {
            descs.Add(new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 0));
        }
        for (int ch = (int)VertexAttribute.TexCoord0; uv > 0; uv -= 4, ch++)
        {
            descs.Add(new VertexAttributeDescriptor((VertexAttribute)ch, VertexAttributeFormat.Float32, Mathf.Min(uv, 4), 0));
        }
        Mesh mesh = new Mesh();
        mesh.name = "GillaWarmUpDust";
        mesh.SetVertexBufferParams(3, descs.ToArray());
        byte[] bytes = new byte[mesh.GetVertexBufferStride(0) * 3];
        mesh.SetVertexBufferData(bytes, 0, 0, bytes.Length);
        mesh.SetVertices(new[] { Vector3.zero, Vector3.up, Vector3.right });
        mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
        mesh.RecalculateBounds();
        dusts[key] = mesh;
        return mesh;
    }

    private static readonly int[] StreamNumbers =
    {
        2, 2, 2, 2, 1, 1, 3, 1, 1, 2, 3, 1, 3, 1, 3, 3, 1, 1, 1, 1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 1, 2, 3,
    };

    // How many floats a particle vertex stream (past colour) takes.
    private static int Numbers(ParticleSystemVertexStream s)
    {
        int i = (int)s - 4;
        if (i >= 0 && i < StreamNumbers.Length)
        {
            return StreamNumbers[i];
        }
        return 1;
    }

    // The prefabs that can be spawned in play: the monsters, the cosmetics, the directors' spawns, the ape,
    // the spawnable items and the dynamite's blast.
    private static IEnumerable<GameObject> Prefabs()
    {
        MonsterCatalog monsters = GillaContent.ScaleFogGroup<MonsterCatalog>("MonsterCatalog");
        if (monsters != null)
        {
            foreach (MonsterCatalog.Entry e in monsters.monsters)
            {
                yield return e.prefab;
            }
        }
        CosmeticCatalog cosmetics = GillaContent.ScaleFogGroup<CosmeticCatalog>("CosmeticCatalog");
        if (cosmetics != null)
        {
            foreach (CosmeticCatalog.Entry e in cosmetics.cosmetics)
            {
                yield return e.prefab;
            }
        }
        foreach (MonsterDirector director in Object.FindObjectsByType<MonsterDirector>(FindObjectsSortMode.InstanceID))
        {
            foreach (MonsterDirector.Spawn s in director.spawns)
            {
                yield return s.prefab;
            }
        }
        foreach (GillaItemDirector director in Object.FindObjectsByType<GillaItemDirector>(FindObjectsSortMode.InstanceID))
        {
            foreach (GillaItemDirector.Kind k in director.kinds)
            {
                yield return k.prefab;
            }
        }
        foreach (GillaSplashDirector splash in Object.FindObjectsByType<GillaSplashDirector>(FindObjectsSortMode.InstanceID))
        {
            yield return splash.monsterPrefab;
        }
        foreach (NetworkBootstrap n in Object.FindObjectsByType<NetworkBootstrap>(FindObjectsSortMode.InstanceID))
        {
            if (n.apePrefab != null)
            {
                yield return n.apePrefab.gameObject;
            }
        }
        GillaSpawnables spawnables = GillaSpawnables.Get();
        if (spawnables == null)
        {
            yield break;
        }
        yield return spawnables.dynamite;
        yield return spawnables.dummy;
        yield return spawnables.woodPickaxe;
        yield return spawnables.metalPickaxe;
        yield return spawnables.backpack;
        yield return spawnables.obsidianPickaxe;
        yield return spawnables.emberPickaxe;
        yield return spawnables.tacticalBackpack;
        if (spawnables.dynamite != null && spawnables.dynamite.TryGetComponent<GillaDynamite>(out GillaDynamite dyn) && dyn.blast != null)
        {
            yield return dyn.blast.gameObject;
        }
    }

    // The materials drawn without a renderer in the scene: every material in the content, and the gore's.
    private static IEnumerable<Material> Others()
    {
        foreach (Material m in GillaContent.PullLamp<Material>(""))
        {
            yield return m;
        }
        GillaGoreAssets gore = GillaContent.ScaleFogGroup<GillaGoreAssets>("GillaGore");
        if (gore == null)
        {
            yield break;
        }
        yield return gore.wound;
        yield return gore.bone;
        yield return gore.strand;
        yield return gore.splat;
        yield return gore.stain;
        yield return gore.chunkMaterial;
        yield return gore.chipMaterial;
        yield return gore.lump;
        yield return gore.spray;
        foreach (GillaGoreAssets.Piece p in gore.pieces)
        {
            yield return p.material;
        }
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }
        Transform camT = cam.transform;
        transform.SetPositionAndRotation(camT.position + camT.forward * 0.4f, camT.rotation * Tilt);
        foreach (Camera c in lensCopies)
        {
            if (c == null)
            {
                continue;
            }
            c.transform.SetPositionAndRotation(camT.position, camT.rotation);
            c.clearFlags = lensCopies.Length > 2 && c == lensCopies[2] ? CameraClearFlags.Skybox : cam.clearFlags;
            c.backgroundColor = cam.backgroundColor;
            c.farClipPlane = Mathf.Max(cam.farClipPlane, 50f);
            c.enabled = true;
        }
        if (frame == 1)
        {
            AddSpecks(Object.FindObjectsByType<GillaPodGore>(FindObjectsSortMode.InstanceID).Where(p => p.body != null).SelectMany(p => p.body.GetComponentsInChildren<Renderer>(true)));
        }
        if (frame <= 1)
        {
            foreach (Transform child in transform)
            {
                if (((cam.cullingMask >> child.gameObject.layer) & 1) == 0)
                {
                    child.gameObject.layer = 0;
                }
            }
        }
        if (frame == 0)
        {
            PracticeParticles();
            Blood.WarmChain(transform.position);
        }
        if (frame == 1)
        {
            CrushPractice();
        }
        if (frame == 2)
        {
            lamp.enabled = true;
            if (dread != null)
            {
                dread.enabled = true;
            }
        }
        if (frame == 4)
        {
            Destroy(gameObject);
        }
        frame++;
    }

    private void OnDestroy()
    {
        if (drawing == this)
        {
            drawing = null;
        }
        RenderPipelineManager.endCameraRendering -= Drawn;
        if (lensCopies != null)
        {
            foreach (Camera c in lensCopies)
            {
                if (c != null)
                {
                    Destroy(c.gameObject);
                }
            }
        }
        if (lensTarget != null)
        {
            lensTarget.Release();
            Destroy(lensTarget);
        }
        if (lensLiv != null)
        {
            lensLiv.Release();
            Destroy(lensLiv);
        }
        if (mirrorTarget != null)
        {
            mirrorTarget.Release();
            Destroy(mirrorTarget);
        }
        if (little != null)
        {
            Destroy(little);
        }
        foreach (Mesh m in dusts.Values)
        {
            if (m != null)
            {
                Destroy(m);
            }
        }
        if (panel != null)
        {
            Destroy(panel);
        }
        if (ripSkin != null)
        {
            Destroy(ripSkin);
        }
        if (ripMat != null)
        {
            Destroy(ripMat);
        }
        if (fleshMat != null)
        {
            Destroy(fleshMat);
        }
        if (boneMat != null)
        {
            Destroy(boneMat);
        }
        foreach (Mesh m in baked)
        {
            if (m != null)
            {
                Destroy(m);
            }
        }
    }
}
