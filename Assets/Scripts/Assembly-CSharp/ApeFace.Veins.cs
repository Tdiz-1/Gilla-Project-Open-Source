// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// The shipped build's mimic eyes (ApeFace.Mimic / VeinsShown / VeinsLayer / Veins / WhiteFrom / MakeVeins /
// EyesOnly / VeinsNow / DropVeins / DestroyThing / OnDestroy and their fields).
// A mimic (the monster disguised as an ape: GillaModeRound.Disguised) gives itself away by its eyes: red
// veins creep over the whites. They're a layer of their own (VeinsLayer): a copy of only the face's eye
// triangles, skinned to the same bones and following the same blend shapes (the scream's swell), drawn over
// the eyes with a see-through material whose picture is a vein mask (veinGlowMap, drawn here once), laid
// on the eye's own UVs only up to where the eye texture's white begins (WhiteFrom), so the pupil and iris
// stay clear whatever eye cosmetic is worn. They fade in when Mimic is set and out when it's cleared;
// VeinsNow sets them at once. Nothing here runs or allocates until veins are wanted.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class ApeFace
{
    // The veins' colour.
    private static readonly Color VeinGlow = new Color(1f, 0.1f, 0.06f, 1f);
    // How far down each eye texture its dark part (pupil and iris) reaches, by texture (WhiteFrom).
    private static readonly Dictionary<Texture, float> EyeWhites = new Dictionary<Texture, float>();
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    private static Material veinMaterial;
    private static Texture veinGlowMap;
    private static bool veinMaterialTried;
    // Tests: every face's veins at this strength (below 0: off, each face goes by its Mimic).
    public static float VeinsForTest = -1f;

    private Vector4 eyeST = new Vector4(1f, 1f, 0f, 0f);
    private SkinnedMeshRenderer veins;
    private Mesh veinMesh;
    private Mesh veinMeshOf;
    // The face's blend shapes the vein layer has too: (the face's index, the layer's index).
    private readonly List<(int face, int layer)> veinShapes = new List<(int face, int layer)>();
    private MaterialPropertyBlock veinBlock;
    private MaterialPropertyBlock eyeRead;
    private readonly List<Material> eyeMats = new List<Material>();
    // When the veins were last set at once (VeinsNow): their pulse counts from it.
    private float veinsAt;

    // This ape is a mimic: its eyes show veins.
    public bool Mimic { get; set; }
    // How strongly its veins show now (0..1).
    public float VeinsShown { get; private set; }
    // The layer the veins are drawn on (null until they've first been shown).
    public SkinnedMeshRenderer VeinsLayer { get { return veins; } }

    private void OnDestroy()
    {
        DropVeins();
    }

    // Shows the veins at this strength straight away; from there they go back to what Mimic says.
    public void VeinsNow(float strength)
    {
        VeinsShown = Mathf.Clamp01(strength);
        veinsAt = Time.time;
        Veins(0f);
    }

    // Takes the vein layer away (it's made again if veins are wanted later).
    public void DropVeins()
    {
        if (veins != null) DestroyThing(veins.gameObject);
        veins = null;
        DestroyThing(veinMesh);
        veinMesh = null;
        veinMeshOf = null;
        veinShapes.Clear();
        VeinsShown = 0f;
    }

    private void Veins()
    {
        Veins(Time.deltaTime);
    }

    private void Veins(float dt)
    {
        float target = VeinsForTest >= 0f ? Mathf.Clamp01(VeinsForTest) : (Mimic ? 1f : 0f);
        if (VeinsShown != target && dt > 0f)
        {
            VeinsShown = Mathf.MoveTowards(VeinsShown, target, dt / (target > VeinsShown ? 0.6f : 0.9f));
        }
        if (VeinsShown <= 0.001f)
        {
            if (veins != null && veins.enabled) veins.enabled = false;
            return;
        }
        if (face == null || eyeSlot < 0) return;
        if ((veins == null || veinMeshOf != face.sharedMesh) && !MakeVeins()) return;
        bool show = face.enabled && face.gameObject.activeInHierarchy;
        if (veins.enabled != show) veins.enabled = show;
        if (!show) return;

        for (int i = 0; i < veinShapes.Count; i++)
        {
            veins.SetBlendShapeWeight(veinShapes[i].layer, face.GetBlendShapeWeight(veinShapes[i].face));
        }

        // The eye as it's drawn now: its picture (an eye cosmetic's through a property block, else its
        // material's) and the UV transform the pupils are kept with.
        if (eyeRead == null) eyeRead = new MaterialPropertyBlock();
        face.GetPropertyBlock(eyeRead, eyeSlot);
        face.GetSharedMaterials(eyeMats);
        Material m = eyeSlot < eyeMats.Count ? eyeMats[eyeSlot] : null;
        Texture eyeTex = eyeRead.HasTexture(BaseMapId) ? eyeRead.GetTexture(BaseMapId) : null;
        if (eyeTex == null && m != null && m.HasProperty(BaseMapId)) eyeTex = m.GetTexture(BaseMapId);
        Vector4 st;
        if (eyeRead.HasVector(BaseMapST)) st = eyeRead.GetVector(BaseMapST);
        else if (m != null && m.HasProperty(BaseMapST)) st = m.GetVector(BaseMapST);
        else st = new Vector4(1f, 1f, 0f, 0f);
        if (st.y == 0f) st.y = 1f;
        eyeST = st;
        eyeMats.Clear();

        // Where the white ends on the mesh's UVs (the texture's v from 1 - white up is pupil and iris).
        float white = WhiteFrom(eyeTex);
        float edge = Mathf.Clamp((1f - white - st.w) / st.y, 0.05f, 1f);
        if (veinBlock == null) veinBlock = new MaterialPropertyBlock();
        float pulse = 0.82f + 0.18f * Mathf.Sin((Time.time - veinsAt) * 3.4f + playerId * 1.7f);
        Color c = VeinGlow * pulse;
        c.a = VeinsShown;
        veinBlock.SetTexture(BaseMapId, veinGlowMap);
        veinBlock.SetTexture(EmissionMapId, veinGlowMap);
        veinBlock.SetVector(BaseMapST, new Vector4(st.x, 1f / edge, st.z, 0f));
        veinBlock.SetColor(BaseColorId, c);
        veinBlock.SetColor(EmissionColorId, VeinGlow * (VeinsShown * pulse));
        veins.SetPropertyBlock(veinBlock);
    }

    // How far down from the top the eye texture's pupil and iris reach (where its white begins), read
    // off the texture once (its rows' whiteness); the pupil setting when it can't be read.
    private float WhiteFrom(Texture dark)
    {
        if (dark == null) return pupilReach;
        float known;
        if (EyeWhites.TryGetValue(dark, out known)) return known;
        float reach = pupilReach;
        Texture2D t = dark as Texture2D;
        if (t != null && t.isReadable)
        {
            try
            {
                int w = t.width;
                int h = t.height;
                Color32[] px = t.GetPixels32();
                float[] rows = new float[h];
                float most = 0f;
                for (int y = 0; y < h; y++)
                {
                    int sum = 0;
                    int row = y * w;
                    for (int x = 0; x < w; x += 2)
                    {
                        Color32 p = px[row + x];
                        sum += Mathf.Min(p.r, Mathf.Min(p.g, p.b));
                    }
                    rows[y] = sum / (255f * ((w + 1) / 2));
                    if (rows[y] > most) most = rows[y];
                }
                // From the top row down, the first row near as white as the whitest.
                for (int y = h - 1; y >= 0; y--)
                {
                    if (rows[y] >= most * 0.6f)
                    {
                        reach = (h - 1 - y) / (float)h;
                        break;
                    }
                }
                reach = Mathf.Clamp(reach, 0.05f, 0.7f);
            }
            catch (UnityException)
            {
                reach = pupilReach;
            }
        }
        EyeWhites[dark] = reach;
        return reach;
    }

    private bool MakeVeins()
    {
        if (face == null || eyeSlot < 0) return false;
        Mesh source = face.sharedMesh;
        if (source == null) return false;
        if (!VeinMaterial()) return false;
        if (veinMeshOf != source)
        {
            DestroyThing(veinMesh);
            veinMesh = EyesOnly(source, eyeSlot, veinShapes);
            veinMeshOf = source;
        }
        if (veinMesh == null) return false;
        if (veins == null)
        {
            GameObject go = new GameObject("Veins");
            go.layer = face.gameObject.layer;
            go.transform.SetParent(face.transform, false);
            veins = go.AddComponent<SkinnedMeshRenderer>();
        }
        veins.sharedMesh = veinMesh;
        veins.bones = face.bones;
        veins.rootBone = face.rootBone;
        veins.localBounds = face.localBounds;
        veins.updateWhenOffscreen = face.updateWhenOffscreen;
        veins.sharedMaterial = veinMaterial;
        veins.shadowCastingMode = ShadowCastingMode.Off;
        veins.receiveShadows = false;
        veins.lightProbeUsage = LightProbeUsage.Off;
        veins.reflectionProbeUsage = ReflectionProbeUsage.Off;
        veins.allowOcclusionWhenDynamic = false;
        veins.gameObject.layer = face.gameObject.layer;
        return true;
    }

    // The see-through material veins are drawn with (from the project's see-through particle material,
    // made alpha-blended), and the vein mask: made once, shared by every face.
    private static bool VeinMaterial()
    {
        if (veinMaterial != null && veinGlowMap != null) return true;
        if (veinMaterialTried) return false;
        veinMaterialTried = true;
        Material from = Resources.Load<Material>("Gilla_PickSpark");
        if (from == null)
        {
            Debug.LogWarning("[ApeFace] no see-through material to draw mimic veins with (Resources/Gilla_PickSpark): mimics' eyes stay plain.");
            return false;
        }
        Material m = new Material(from);
        m.name = "Gilla_MimicVeins";
        m.hideFlags = HideFlags.DontSave;
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        m.renderQueue = 3001;
        veinMaterial = m;
        veinGlowMap = VeinMask();
        return true;
    }

    // Veins on a see-through sheet laid over the eyeball's UVs: they rise from its back (v = 0) towards
    // the iris (v = 1), branching and thinning, and wrap around it (u repeats).
    private static Texture2D VeinMask()
    {
        const int S = 128;
        float[] a = new float[S * S];
        System.Random rng = new System.Random(4129);
        for (int n = 0; n < 15; n++)
        {
            float u = (float)rng.NextDouble();
            Grow(a, S, rng, u, 0f, 0.5f + (float)rng.NextDouble() * 0.45f, 1.7f, 2);
        }
        Texture2D t = new Texture2D(S, S, TextureFormat.RGBA32, true, true);
        t.name = "Gilla_MimicVeinMask";
        t.hideFlags = HideFlags.DontSave;
        t.wrapModeU = TextureWrapMode.Repeat;
        t.wrapModeV = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[S * S];
        for (int i = 0; i < px.Length; i++)
        {
            int y = i / S;
            // Nothing on the top and bottom rows (clamped beyond the white, and the eyeball's back).
            float k = (y == 0 || y >= S - 2) ? 0f : Mathf.Clamp01(a[i]);
            byte v = (byte)Mathf.RoundToInt(k * 255f);
            px[i] = new Color32(255, 255, 255, v);
        }
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    private static void Grow(float[] a, int s, System.Random rng, float u, float v, float top, float width, int branches)
    {
        float dir = 0f;
        float step = 1f / s;
        float start = v;
        while (v < top)
        {
            dir += ((float)rng.NextDouble() - 0.5f) * 0.6f;
            dir = Mathf.Clamp(dir, -0.9f, 0.9f);
            u += Mathf.Sin(dir) * step;
            v += Mathf.Cos(dir) * step;
            float along = Mathf.Clamp01((v - start) / Mathf.Max(top - start, 0.01f));
            float r = Mathf.Lerp(width, 0.45f, along);
            Dot(a, s, u, v, r, Mathf.Lerp(1f, 0.55f, along));
            if (branches > 0 && rng.NextDouble() < 0.018)
            {
                Grow(a, s, rng, u, v, Mathf.Min(top, v + 0.1f + (float)rng.NextDouble() * 0.25f), r * 0.75f, branches - 1);
            }
        }
    }

    private static void Dot(float[] a, int s, float u, float v, float r, float strength)
    {
        float cx = u * s;
        float cy = v * s;
        int rr = Mathf.CeilToInt(r + 1f);
        for (int dy = -rr; dy <= rr; dy++)
        {
            int y = Mathf.FloorToInt(cy) + dy;
            if (y < 0 || y >= s) continue;
            for (int dx = -rr; dx <= rr; dx++)
            {
                int x = Mathf.FloorToInt(cx) + dx;
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float k = Mathf.Clamp01(r + 0.5f - d) * strength;
                if (k <= 0f) continue;
                int xi = ((x % s) + s) % s;
                int i = y * s + xi;
                if (k > a[i]) a[i] = k;
            }
        }
    }

    // A mesh of only one submesh's triangles (the eyes'), its vertices, skin weights and the blend shapes
    // that move them, pushed out a hair along their normals so it lies over the eyes, not into them.
    // Null if the source can't be read.
    private static Mesh EyesOnly(Mesh source, int slot, List<(int face, int layer)> shapes)
    {
        shapes.Clear();
        if (source == null || !source.isReadable || slot < 0 || slot >= source.subMeshCount) return null;
        int[] tris = source.GetTriangles(slot);
        if (tris.Length == 0) return null;
        int count = source.vertexCount;
        int[] map = new int[count];
        for (int i = 0; i < count; i++) map[i] = -1;
        List<int> used = new List<int>();
        for (int i = 0; i < tris.Length; i++)
        {
            int v = tris[i];
            if (map[v] < 0)
            {
                map[v] = used.Count;
                used.Add(v);
            }
            tris[i] = map[v];
        }
        Vector3[] verts = source.vertices;
        Vector3[] norms = source.normals;
        Vector2[] uvs = source.uv;
        BoneWeight[] weights = source.boneWeights;
        int n = used.Count;
        Vector3[] v2 = new Vector3[n];
        Vector3[] n2 = new Vector3[n];
        Vector2[] uv2 = new Vector2[n];
        Color32[] c2 = new Color32[n];
        BoneWeight[] w2 = new BoneWeight[n];
        bool hasNormals = norms != null && norms.Length == count;
        bool hasUv = uvs != null && uvs.Length == count;
        bool hasWeights = weights != null && weights.Length == count;
        float lift = Mathf.Max(source.bounds.extents.magnitude * 0.004f, 0.00005f);
        for (int i = 0; i < n; i++)
        {
            int o = used[i];
            Vector3 nn = hasNormals ? norms[o] : Vector3.zero;
            v2[i] = verts[o] + nn * lift;
            n2[i] = nn;
            uv2[i] = hasUv ? uvs[o] : Vector2.zero;
            c2[i] = new Color32(255, 255, 255, 255);
            if (hasWeights) w2[i] = weights[o];
        }
        Mesh m = new Mesh();
        m.name = source.name + "_Veins";
        m.hideFlags = HideFlags.DontSave;
        m.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        m.vertices = v2;
        if (hasNormals) m.normals = n2;
        m.uv = uv2;
        m.colors32 = c2;
        m.SetTriangles(tris, 0);
        if (hasWeights) m.boneWeights = w2;
        m.bindposes = source.bindposes;

        Vector3[] dv = new Vector3[count];
        Vector3[] dn = new Vector3[count];
        Vector3[] dt = new Vector3[count];
        Vector3[] sv = new Vector3[n];
        Vector3[] sn = new Vector3[n];
        Vector3[] st = new Vector3[n];
        for (int s = 0; s < source.blendShapeCount; s++)
        {
            int frames = source.GetBlendShapeFrameCount(s);
            bool moves = false;
            for (int f = 0; f < frames && !moves; f++)
            {
                source.GetBlendShapeFrameVertices(s, f, dv, null, null);
                for (int i = 0; i < n; i++)
                {
                    if (dv[used[i]].sqrMagnitude > 1e-14f)
                    {
                        moves = true;
                        break;
                    }
                }
            }
            if (!moves) continue;
            string name = source.GetBlendShapeName(s);
            for (int f = 0; f < frames; f++)
            {
                source.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                for (int i = 0; i < n; i++)
                {
                    sv[i] = dv[used[i]];
                    sn[i] = dn[used[i]];
                    st[i] = dt[used[i]];
                }
                m.AddBlendShapeFrame(name, source.GetBlendShapeFrameWeight(s, f), sv, sn, st);
            }
            shapes.Add((s, m.blendShapeCount - 1));
        }
        m.RecalculateBounds();
        return m;
    }

    private static void DestroyThing(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}
