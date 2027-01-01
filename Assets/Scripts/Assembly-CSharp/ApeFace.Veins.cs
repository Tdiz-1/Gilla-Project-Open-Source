// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP), not the original source.
// A mimic's eyes (Mimic: the monster disguised as an ape) give it away now and then: veins flash over the
// whites for a moment every few seconds. They're a layer of their own (VeinsLayer): a copy of only the face's
// eye triangles, pushed out a little from each eyeball, skinned to the same bones and following the same
// blend shapes, drawn with the Gilla_EyeVeins material (loaded once). The vein picture is laid on the eye's
// UVs up to where its white begins (WhiteFrom, known per eye texture), and some eyes take other veins
// (dark eyes, the shining Gilla_SkinEye_Yellow). VeinsNow shows them at a strength at once (tests, viewers).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class ApeFace
{
    private static readonly Color VeinGlow = new Color(0.9f, 0.9f, 0.9f, 1f);
    private static readonly Color ShiningVeins = new Color(1.5f, 0.1f, 0.08f, 1f);
    // Each eye texture's white: how far down it its pupil and iris reach, and whether it's a dark eye.
    private static readonly Dictionary<string, (float, bool)> EyeWhites = new Dictionary<string, (float, bool)>
    {
        { "BludApe_Eye", (0.234f, false) },
        { "Gilla_CosEye_BigBlueEyes", (0.23f, false) },
        { "Gilla_CosEye_BigPupils", (0.3f, false) },
        { "Gilla_CosEye_BlueEyes", (0.21f, false) },
        { "Gilla_CosEye_GoldEyes", (0.21f, false) },
        { "Gilla_CosEye_GreenEyes", (0.21f, false) },
        { "Gilla_CosEye_PugEyes", (0.3f, false) },
        { "Gilla_CosEye_RedEyes", (0.21f, false) },
        { "Gilla_CosEye_TinyPupils", (0.05f, false) },
        { "Gilla_SkinEye_Burning", (0.234f, true) },
        { "Gilla_SkinEye_Star", (0.234f, true) },
        { "Gilla_SkinEye_Slit", (0.234f, false) },
        { "Gilla_SkinEye_Yellow", (0.07f, false) },
    };
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    private static Material veinMaterial;
    private static Texture veinGlowMap;
    private static Texture veinMap;
    private static bool veinMaterialTried;
    // Tests: every mimic's veins at this strength (below 0: they come and go on their own).
    public static float VeinsForTest = -1f;

    private Vector4 eyeST = new Vector4(1f, 1f, 0f, 0f);
    private SkinnedMeshRenderer veins;
    private Mesh veinMesh;
    private Mesh veinMeshOf;
    // The face's blend shapes the vein layer has too: (the face's index, the layer's index).
    private (int, int)[] veinShapes = System.Array.Empty<(int, int)>();
    private MaterialPropertyBlock veinBlock;
    private MaterialPropertyBlock eyeRead;
    private readonly List<Material> eyeMats = new List<Material>();
    // When the veins next show (below 0: not set).
    private float veinsAt = -1f;

    // How strongly the veins show now (0..1).
    public float VeinsShown { get; private set; }
    // The layer the veins are drawn on (null until they've first been shown).
    public SkinnedMeshRenderer VeinsLayer { get { return veins; } }

    private void Veins()
    {
        if (!Mimic || face == null || eyeSlot < 0)
        {
            veinsAt = -1f;
            VeinsShown = 0f;
            if (veins != null && veins.enabled) veins.enabled = false;
            return;
        }
        float now = Time.time;
        float shown = VeinsForTest;
        if (shown < 0f)
        {
            // Now and then: they come in over 0.6 s, stay 0.9 s and go over 1.1 s, every 3 to 6 s.
            if (veinsAt < 0f) veinsAt = now + UnityEngine.Random.Range(1f, 3f);
            float since = now - veinsAt;
            if (since > 2.6f)
            {
                veinsAt = now + UnityEngine.Random.Range(3f, 6f);
                since = now - veinsAt;
            }
            if (since <= 0f) shown = 0f;
            else if (since < 0.6f) shown = Mathf.SmoothStep(0f, 1f, since / 0.6f);
            else if (since < 1.5f) shown = 1f;
            else shown = Mathf.SmoothStep(1f, 0f, (since - 0.6f - 0.9f) / 1.1f);
        }
        else if (shown > 1f)
        {
            shown = 1f;
        }
        VeinsShown = shown;
        if (shown <= 0.002f)
        {
            if (veins != null && veins.enabled) veins.enabled = false;
            return;
        }

        if ((veins == null || veinMeshOf != face.sharedMesh) && !MakeVeins()) return;
        bool show = face.enabled && face.gameObject.activeInHierarchy && !face.forceRenderingOff
            && face.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
        if (veins.enabled != show) veins.enabled = show;
        if (!show) return;
        if (veins.gameObject.layer != face.gameObject.layer) veins.gameObject.layer = face.gameObject.layer;

        for (int i = 0; i < veinShapes.Length; i++)
        {
            veins.SetBlendShapeWeight(veinShapes[i].Item2, face.GetBlendShapeWeight(veinShapes[i].Item1));
        }

        float white = WhiteFrom(out bool dark, out bool shining);
        veinBlock.Clear();
        // The picture laid from the eyeball's back up to where the white ends (kept with the pupils' ST).
        float w = Mathf.Min(white, 0.32f);
        float k = 0.164f / (0.4f - w);
        veinBlock.SetVector(BaseMapST, new Vector4(1f, eyeST.y * k, 0f, w * k + 0.764f - eyeST.y * k));
        float c = shining ? 0f : 1f;
        veinBlock.SetColor(BaseColorId, new Color(c, c, c, shown));
        if (shining) veinBlock.SetColor(EmissionColorId, ShiningVeins);
        else if (dark) veinBlock.SetColor(EmissionColorId, VeinGlow);
        else veinBlock.SetColor(EmissionColorId, new Color(0f, 0f, 0f, 1f));
        if (shining && veinMap != null) veinBlock.SetTexture(EmissionMapId, veinMap);
        if (dark && veinGlowMap != null) veinBlock.SetTexture(BaseMapId, veinGlowMap);
        veins.SetPropertyBlock(veinBlock);
    }

    // Where the eye's white begins on its texture (from the top: its pupil and iris), by the texture's name;
    // the pupil setting for eyes not known. Dark: a dark eye (its veins glow); shining: Gilla_SkinEye_Yellow.
    private float WhiteFrom(out bool dark, out bool shining)
    {
        shining = false;
        dark = false;
        if (eyeRead == null) eyeRead = new MaterialPropertyBlock();
        face.GetPropertyBlock(eyeRead, eyeSlot);
        Texture tex = eyeRead.HasTexture(BaseMapId) ? eyeRead.GetTexture(BaseMapId) : null;
        if (tex == null)
        {
            face.GetSharedMaterials(eyeMats);
            Material m = eyeSlot < eyeMats.Count ? eyeMats[eyeSlot] : null;
            if (m != null && m.HasProperty(BaseMapId)) tex = m.GetTexture(BaseMapId);
        }
        string name = tex != null ? tex.name : null;
        shining = name == "Gilla_SkinEye_Yellow";
        if (name != null && EyeWhites.TryGetValue(name, out (float, bool) known))
        {
            dark = known.Item2;
            return known.Item1;
        }
        return pupilReach;
    }

    private bool MakeVeins()
    {
        if (!veinMaterialTried)
        {
            veinMaterialTried = true;
            veinMaterial = GillaContent.ScaleFogGroup<Material>("Gilla_EyeVeins");
            veinGlowMap = veinMaterial != null && veinMaterial.HasProperty(EmissionMapId) ? veinMaterial.GetTexture(EmissionMapId) : null;
            veinMap = veinMaterial != null && veinMaterial.HasProperty(BaseMapId) ? veinMaterial.GetTexture(BaseMapId) : null;
        }
        Mesh source = face.sharedMesh;
        if (veinMaterial == null || source == null || !source.isReadable || eyeSlot >= source.subMeshCount) return false;
        Mesh made = EyesOnly(source, eyeSlot, out (int, int)[] shapes);
        if (made == null) return false;
        if (veinMesh != null) DestroyThing(veinMesh);
        veinMesh = made;
        veinMeshOf = source;
        veinShapes = shapes;
        if (veins == null)
        {
            GameObject go = new GameObject("GillaEyeVeins (" + name + ")");
            veins = go.AddComponent<SkinnedMeshRenderer>();
            veins.shadowCastingMode = ShadowCastingMode.Off;
            veins.sharedMaterial = veinMaterial;
            veinBlock = new MaterialPropertyBlock();
        }
        veins.sharedMesh = veinMesh;
        veins.bones = face.bones;
        veins.rootBone = face.rootBone;
        veins.localBounds = face.localBounds;
        veins.receiveShadows = face.receiveShadows;
        veins.lightProbeUsage = face.lightProbeUsage;
        veins.reflectionProbeUsage = face.reflectionProbeUsage;
        veins.probeAnchor = face.probeAnchor != null ? face.probeAnchor : face.rootBone;
        veins.updateWhenOffscreen = false;
        return true;
    }

    // A mesh of only one submesh's triangles (the eyes'): their vertices, pushed out along their normals by
    // a little of their eyeball's size (each eye bone's mean radius), their skin weights, and the blend
    // shapes that move them (shapes: the source's index and the copy's). Null if the source won't do.
    private static Mesh EyesOnly(Mesh source, int slot, out (int, int)[] shapes)
    {
        shapes = System.Array.Empty<(int, int)>();
        int[] tris = source.GetTriangles(slot);
        if (tris.Length == 0) return null;
        Vector3[] verts = source.vertices;
        Vector3[] normals = source.normals;
        Vector2[] uv = source.uv;
        BoneWeight[] weights = source.boneWeights;
        if (normals.Length != verts.Length || uv.Length != normals.Length || weights.Length != normals.Length) return null;

        Dictionary<int, int> map = new Dictionary<int, int>();
        List<int> used = new List<int>();
        int[] newTris = new int[tris.Length];
        for (int i = 0; i < tris.Length; i++)
        {
            if (!map.TryGetValue(tris[i], out int j))
            {
                j = used.Count;
                map[tris[i]] = j;
                used.Add(tris[i]);
            }
            newTris[i] = j;
        }

        // Each eye bone's eyeball: its middle, then how far its vertices are from it on average.
        Dictionary<int, (Vector3, int)> middles = new Dictionary<int, (Vector3, int)>();
        foreach (int v in used)
        {
            int bone = weights[v].boneIndex0;
            middles.TryGetValue(bone, out (Vector3, int) sum);
            middles[bone] = (sum.Item1 + verts[v], sum.Item2 + 1);
        }
        Dictionary<int, float> radii = new Dictionary<int, float>();
        foreach (KeyValuePair<int, (Vector3, int)> pair in middles)
        {
            Vector3 middle = pair.Value.Item1 / pair.Value.Item2;
            float total = 0f;
            int count = 0;
            foreach (int v in used)
            {
                if (weights[v].boneIndex0 != pair.Key) continue;
                count++;
                total += (verts[v] - middle).magnitude;
            }
            radii[pair.Key] = count > 0 ? total / count : 0f;
        }

        int n = used.Count;
        Vector3[] v2 = new Vector3[n];
        Vector3[] n2 = new Vector3[n];
        Vector2[] uv2 = new Vector2[n];
        BoneWeight[] w2 = new BoneWeight[n];
        for (int i = 0; i < n; i++)
        {
            int o = used[i];
            n2[i] = normals[o];
            uv2[i] = uv[o];
            w2[i] = weights[o];
            float lift = radii.TryGetValue(weights[o].boneIndex0, out float r) ? r * 0.012f : 0f;
            v2[i] = verts[o] + normals[o] * lift;
        }
        Mesh m = new Mesh();
        m.name = source.name + " (veins)";
        m.vertices = v2;
        m.normals = n2;
        m.uv = uv2;
        m.boneWeights = w2;
        m.bindposes = source.bindposes;
        m.SetTriangles(newTris, 0);

        List<(int, int)> kept = new List<(int, int)>();
        Vector3[] dv = new Vector3[source.vertexCount];
        Vector3[] dn = new Vector3[source.vertexCount];
        Vector3[] dt = new Vector3[source.vertexCount];
        for (int s = 0; s < source.blendShapeCount; s++)
        {
            int frames = source.GetBlendShapeFrameCount(s);
            Vector3[][] fv = new Vector3[frames][];
            Vector3[][] fn = new Vector3[frames][];
            Vector3[][] ft = new Vector3[frames][];
            bool moves = false;
            for (int f = 0; f < frames; f++)
            {
                source.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                fv[f] = new Vector3[n];
                fn[f] = new Vector3[n];
                ft[f] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    fv[f][i] = dv[used[i]];
                    fn[f][i] = dn[used[i]];
                    ft[f][i] = dt[used[i]];
                    moves |= fv[f][i].sqrMagnitude > 1e-12f;
                }
            }
            if (!moves) continue;
            string shapeName = source.GetBlendShapeName(s);
            for (int f = 0; f < frames; f++)
            {
                m.AddBlendShapeFrame(shapeName, source.GetBlendShapeFrameWeight(s, f), fv[f], fn[f], ft[f]);
            }
            kept.Add((s, m.GetBlendShapeIndex(shapeName)));
        }
        shapes = kept.ToArray();
        m.RecalculateBounds();
        return m;
    }

    // Shows the veins at this strength now (the face set up first if it isn't yet), then goes back to
    // what it was.
    public void VeinsNow(float strength)
    {
        if (!ready) Start();
        float was = VeinsForTest;
        VeinsForTest = strength;
        Pupils(1f);
        Veins();
        VeinsForTest = was;
    }

    // Takes the vein layer away (it's made again if veins are wanted later).
    public void DropVeins()
    {
        if (veins != null) DestroyThing(veins.gameObject);
        if (veinMesh != null) DestroyThing(veinMesh);
        veins = null;
        veinMesh = null;
        veinMeshOf = null;
    }

    private static void DestroyThing(Object o)
    {
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
