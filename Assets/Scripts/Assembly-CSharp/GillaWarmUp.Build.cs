// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored from the shipped build's metadata (GillaWarmUp's members; no method bodies survived).
//  - A material is warmed once per way it's drawn (Signature: its shader, keywords, render queue, and
//    whether it's skinned / lightmapped), not once per material, and never again this session (Warmed).
//  - Specks are drawn with a four-vertex copy of their mesh (Four) that has every vertex attribute the
//    real mesh has, so the GPU sets up the same vertex layout as in play (that's what costs a hitch on
//    the Quest), without drawing whole meshes.
//  - The practice ape is torn (KillPractice: its flesh and bone caps) and sawn (SawPractice: the saw-cut
//    shader's kerfs) before it's put back, and the gore's flesh and bone are drawn plainly (Plain).
//  - The LIV camera's lens is copied for a few frames into a small target with LIV's formats, with and
//    without post-processing (LensCopies / Drawn: LensFrames, LensPostFrames, LensColour, LensDepth).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

public partial class GillaWarmUp
{
    private const int LensSize = 32;

    private Material fleshMat;
    private Material boneMat;
    private readonly Dictionary<SkinnedMeshRenderer, Material[]> unhurtMats = new Dictionary<SkinnedMeshRenderer, Material[]>();
    private static readonly HashSet<string> Warmed = new HashSet<string>();
    private readonly List<Camera> lensCopies = new List<Camera>();
    private RenderTexture lensTarget;
    private readonly Dictionary<Mesh, Mesh> fours = new Dictionary<Mesh, Mesh>();

    public static int LensFrames { get; private set; }
    public static int LensPostFrames { get; private set; }
    public static GraphicsFormat LensColour { get; private set; }
    public static GraphicsFormat LensDepth { get; private set; }
    public static bool KilledPractice { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ForgetWarmed()
    {
        Warmed.Clear();
        LensFrames = 0;
        LensPostFrames = 0;
        KilledPractice = false;
    }

    // How a material is drawn on a renderer: the same signature, the same GPU programs.
    public static string Signature(Renderer r, Material m)
    {
        if (m == null) return "";
        string shader = m.shader != null ? m.shader.name : "?";
        string[] words = m.shaderKeywords ?? new string[0];
        Array.Sort(words, StringComparer.Ordinal);
        string kind = r is SkinnedMeshRenderer ? "skin" : r is ParticleSystemRenderer ? "fx" : r != null ? "mesh" : "none";
        bool lightmapped = r != null && r.lightmapIndex >= 0 && r.lightmapIndex < LightmapSettings.lightmaps.Length;
        return shader + "|" + string.Join(" ", words) + "|" + m.renderQueue + "|" + kind + (lightmapped ? "|lm" : "") + (r != null && r.receiveShadows ? "|rs" : "");
    }

    // Whether any of the materials, drawn by r, is still to be warmed; the new ones are marked warmed.
    private static bool AnyNew(Renderer r, Material[] mats)
    {
        bool any = false;
        foreach (Material m in mats)
        {
            if (m == null) continue;
            any |= Warmed.Add(Signature(r, m));
        }
        return any;
    }

    // The LIV lens drawn a few frames by copies into a small target of LIV's formats.
    private void LensCopies()
    {
        GillaLivLens lens = UnityEngine.Object.FindAnyObjectByType<GillaLivLens>(FindObjectsInactive.Include);
        Camera like = lens != null && lens.Cam != null ? lens.Cam : Camera.main;
        if (like == null) return;
        try
        {
            lensTarget = GillaLivLens.TargetLike(LensSize, LensSize);
            LensColour = lensTarget.graphicsFormat;
            LensDepth = lensTarget.depthStencilFormat;
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject(i == 0 ? "LensCopy" : "LensCopyPost");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0f, -Ahead / Size);   // where the eyes are, looking at the specks
                Camera cam = go.AddComponent<Camera>();
                cam.CopyFrom(like);
                cam.enabled = true;
                cam.targetTexture = lensTarget;
                cam.depth = like.depth - 1 - i;
                GillaLivLens.Configure(cam, i == 1);
                lensCopies.Add(cam);
            }
            RenderPipelineManager.endCameraRendering += Drawn;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaWarmUp] no lens copies: " + e.Message);
        }
    }

    private void Drawn(ScriptableRenderContext context, Camera cam)
    {
        int i = lensCopies.IndexOf(cam);
        if (i < 0) return;
        if (i == 1) LensPostFrames = LensPostFrames + 1;
        else LensFrames = LensFrames + 1;
    }

    private void DropLensCopies()
    {
        RenderPipelineManager.endCameraRendering -= Drawn;
        foreach (Camera c in lensCopies)
        {
            if (c != null)
            {
                c.targetTexture = null;
                Destroy(c.gameObject);
            }
        }
        lensCopies.Clear();
        if (lensTarget != null)
        {
            lensTarget.Release();
            Destroy(lensTarget);
            lensTarget = null;
        }
    }

    // The practice ape torn: its stumps' flesh and bone caps drawn, then it's whole again.
    private void KillPractice(Transform under, Dismemberment from)
    {
        if (from == null) return;
        try
        {
            from.spawnPieces = false;   // no pieces, blood or sounds: only the caps
            SkinnedMeshRenderer[] skins = from.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer s in skins)
            {
                if (s != null && !unhurtMats.ContainsKey(s)) unhurtMats[s] = s.sharedMaterials;
            }
            foreach (ApePart part in new[] { ApePart.Head, ApePart.ArmL, ApePart.ArmR })
            {
                from.Tear(part, Vector3.zero);
            }
            foreach (SkinnedMeshRenderer s in skins)
            {
                if (s == null || s.sharedMesh == null) continue;
                Piece(s, s.sharedMaterials);
            }
            from.ResetAll();
            foreach (KeyValuePair<SkinnedMeshRenderer, Material[]> kv in unhurtMats)
            {
                if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            }
            KilledPractice = true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaWarmUp] practice kill: " + e.Message);
        }
        GillaGoreAssets gore = Resources.Load<GillaGoreAssets>("GillaGore");
        fleshMat = gore != null ? gore.wound : Dismemberment.Flesh;
        boneMat = gore != null ? gore.bone : null;
        Mesh any = Little();
        SkinnedMeshRenderer first = from.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (first != null && first.sharedMesh != null) any = Four(first.sharedMesh);
        if (fleshMat != null) Plain("PracticeFlesh", any, fleshMat);
        if (boneMat != null) Plain("PracticeBone", any, boneMat);
    }

    // The practice ape's skins drawn with a saw cut in them (Gilla/ApeWounded's kerfs).
    private void SawPractice(Transform under)
    {
        if (under == null) return;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        foreach (SkinnedMeshRenderer s in under.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s == null || s.sharedMesh == null) continue;
            Vector3 middle = s.sharedMesh.bounds.center;
            s.GetPropertyBlock(block);
            block.SetVector("_Kerf0C", new Vector4(middle.x, middle.y, middle.z, 0f));
            block.SetVector("_Kerf0N", new Vector4(1f, 0f, 0f, 0f));
            block.SetVector("_Kerf0D", new Vector4(0f, 0f, 1f, 0.02f));
            s.SetPropertyBlock(block);
        }
    }

    // A plain renderer of mesh with mat, to be drawn with the rest.
    private void Plain(string name, Mesh mesh, Material mat)
    {
        if (mesh == null || mat == null) return;
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        Specks = Specks + 1;
    }

    // Four vertices of from, with all its vertex attributes (and its sub-meshes): the same vertex
    // layout as the real thing, next to nothing to draw.
    private Mesh Four(Mesh from)
    {
        if (from == null) return Little();
        Mesh four;
        if (fours.TryGetValue(from, out four) && four != null) return four;
        four = null;
        try
        {
            if (!from.isReadable || from.vertexCount < 3)
            {
                four = from;
            }
            else
            {
                int n = Mathf.Min(4, from.vertexCount);
                four = new Mesh();
                four.name = "GillaWarmUpFour";
                List<Vector3> v3 = new List<Vector3>();
                from.GetVertices(v3);
                four.SetVertices(v3.GetRange(0, n));
                if (from.HasVertexAttribute(VertexAttribute.Normal))
                {
                    from.GetNormals(v3);
                    four.SetNormals(v3.GetRange(0, n));
                }
                if (from.HasVertexAttribute(VertexAttribute.Tangent))
                {
                    List<Vector4> t = new List<Vector4>();
                    from.GetTangents(t);
                    four.SetTangents(t.GetRange(0, n));
                }
                if (from.HasVertexAttribute(VertexAttribute.Color))
                {
                    List<Color32> c = new List<Color32>();
                    from.GetColors(c);
                    four.SetColors(c.GetRange(0, n));
                }
                for (int ch = 0; ch < 8; ch++)
                {
                    if (!from.HasVertexAttribute(VertexAttribute.TexCoord0 + ch)) continue;
                    List<Vector4> uv = new List<Vector4>();
                    from.GetUVs(ch, uv);
                    four.SetUVs(ch, uv.GetRange(0, n));
                }
                BoneWeight[] weights = from.boneWeights;
                if (weights != null && weights.Length >= n)
                {
                    four.boneWeights = weights.Take(n).ToArray();
                    four.bindposes = from.bindposes;
                }
                int subs = Mathf.Max(1, from.subMeshCount);
                four.subMeshCount = subs;
                int[] tri = n >= 4 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 1, 2 };
                for (int s = 0; s < subs; s++) four.SetTriangles(tri, s);
                four.RecalculateBounds();
                baked.Add(four);
            }
        }
        catch (Exception)
        {
            four = from;
        }
        fours[from] = four;
        return four;
    }
}
