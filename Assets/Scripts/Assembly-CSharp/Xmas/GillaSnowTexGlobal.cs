// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build.
// Christmas update: the snow and frost laid over the whole map by Gilla/LitSnowTex, Gilla/Rock, Gilla/Ore,
// Gilla/RimLit and Gilla/PvpHall (their globals _GillaSnowTex* live here).
// amount: snow on what faces up; walls: frost on what faces sideways; lighter inside the places named;
// frost (frostIn boxes, or the cave when frostInCave) has its own amount and colour. Before each camera
// draws, the values are blended for where that camera is (blendMetres wide), so walking in and out is soft.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class GillaSnowTexGlobal : MonoBehaviour
{
    [Range(0f, 1f)] public float amount = 0.45f;
    [Range(0f, 1f)] public float walls = 0.12f;
    public float scale = 8f;
    public Color colour = new Color(0.9f, 0.94f, 1f, 1f);
    public Texture2D mask;
    [Tooltip("Places (GillaPlaces names) where the snow is lighter")]
    public string[] lighterIn = new string[] { "BE THE MONSTER's maps" };
    [Range(0f, 1f)] public float lighterAmount = 0.25f;
    [Range(0f, 1f)] public float lighterWalls = 0.06f;
    public Bounds[] frostIn = new Bounds[0];
    public bool frostInCave;
    public Bounds[] notFrost = new Bounds[0];
    [Range(0f, 1f)] public float frostAmount = 0.62f;
    [Range(0f, 1f)] public float frostWalls = 0.38f;
    // RECOVERY: unsure — the build stores frostColour's b/a from a vector register the disassembler printed as 0; 1,1 assumed.
    public Color frostColour = new Color(0.8f, 0.9f, 1f, 1f);
    public float blendMetres = 4f;

    private static readonly int Amount = Shader.PropertyToID("_GillaSnowTexAmount");
    private static readonly int Walls = Shader.PropertyToID("_GillaSnowTexWalls");
    private static readonly int Scale = Shader.PropertyToID("_GillaSnowTexScale");
    private static readonly int Colour = Shader.PropertyToID("_GillaSnowTexColor");
    private static readonly int Mask = Shader.PropertyToID("_GillaSnowTex");

    private readonly List<Bounds> lighterAreas = new List<Bounds>();
    private CommandBuffer setter;

    private void OnEnable()
    {
        Apply();
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private void OnValidate()
    {
        if (isActiveAndEnabled) Apply();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        Shader.SetGlobalFloat(Amount, 0f);
        if (setter != null)
        {
            setter.Release();
            setter = null;
        }
    }

    private void Apply()
    {
        // No mask: no snow at all.
        Shader.SetGlobalFloat(Amount, mask != null ? amount : 0f);
        Shader.SetGlobalFloat(Walls, walls);
        Shader.SetGlobalFloat(Scale, Mathf.Max(0.05f, scale));
        Shader.SetGlobalColor(Colour, colour);
        if (mask != null) Shader.SetGlobalTexture(Mask, mask);
        FindLighter();
    }

    // The areas of the GillaPlaces named in lighterIn.
    private void FindLighter()
    {
        lighterAreas.Clear();
        GillaPlaces places = Object.FindAnyObjectByType<GillaPlaces>(FindObjectsInactive.Include);
        if (places == null || places.places == null || lighterIn == null) return;
        for (int i = 0; i < places.places.Length; i++)
        {
            GillaPlaces.Place p = places.places[i];
            if (p == null) continue;
            if (System.Array.IndexOf(lighterIn, p.name) >= 0) lighterAreas.Add(p.area);
        }
    }

    public bool LighterAt(Vector3 at)
    {
        foreach (Bounds b in lighterAreas)
        {
            if (b.Contains(at)) return true;
        }
        return false;
    }

    // (amount, walls) right at a point, without blending.
    public (float, float) At(Vector3 at)
    {
        if (FrostAt(at)) return (frostAmount, frostWalls);
        if (LighterAt(at)) return (lighterAmount, lighterWalls);
        return (amount, walls);
    }

    public bool FrostAt(Vector3 at)
    {
        if (frostIn != null)
        {
            for (int i = 0; i < frostIn.Length; i++)
            {
                if (frostIn[i].Contains(at)) return true;
            }
        }
        if (!frostInCave) return false;
        GillaCaveSwitch cave = GillaCaveSwitch.Instance;
        if (cave == null && !Application.isPlaying) cave = Object.FindAnyObjectByType<GillaCaveSwitch>(FindObjectsInactive.Include);
        if (cave == null || !cave.Inside(at)) return false;
        if (notFrost != null)
        {
            for (int i = 0; i < notFrost.Length; i++)
            {
                if (notFrost[i].Contains(at)) return false;
            }
        }
        return true;
    }

    // (amount, walls, colour) for a camera at this point, faded over blendMetres at the edges of the areas.
    public (float, float, Color) Blended(Vector3 at)
    {
        float r = blendMetres * 0.5f;
        if (r < 0.01f)
        {
            (float a, float w) = At(at);
            return (a, w, FrostAt(at) ? frostColour : colour);
        }

        float frost = 0f;
        if (frostIn != null)
        {
            for (int i = 0; i < frostIn.Length; i++) frost += Share(frostIn[i], at, r);
        }
        if (frostInCave)
        {
            GillaCaveSwitch cave = GillaCaveSwitch.Instance;
            if (cave == null && !Application.isPlaying) cave = Object.FindAnyObjectByType<GillaCaveSwitch>(FindObjectsInactive.Include);
            if (cave != null)
            {
                float inCave = Share(cave.below, at, r);
                if (cave.belowToo != null)
                {
                    for (int i = 0; i < cave.belowToo.Length; i++) inCave += Share(cave.belowToo[i], at, r);
                }
                if (notFrost != null)
                {
                    for (int i = 0; i < notFrost.Length; i++) inCave -= Share(notFrost[i], at, r);
                }
                frost += Mathf.Max(0f, inCave);
            }
        }
        frost = Mathf.Clamp01(frost);

        float lighter = 0f;
        foreach (Bounds b in lighterAreas) lighter += Share(b, at, r);
        lighter = Mathf.Clamp01(lighter);

        float rest = 1f - frost;
        float light = rest * lighter;
        float normal = rest - light;
        Color c = colour * rest + frostColour * frost;
        float am = amount * normal + frost * frostAmount + light * lighterAmount;
        float wa = walls * normal + frost * frostWalls + light * lighterWalls;
        return (am, wa, c);
    }

    // How much of a cube 2r wide around the point lies inside the box (0..1).
    private static float Share(Bounds b, Vector3 at, float r)
    {
        float share = 1f;
        Vector3 min = b.min;
        Vector3 max = b.max;
        for (int i = 0; i < 3; i++)
        {
            float hi = Mathf.Min(max[i], at[i] + r);
            float lo = Mathf.Max(min[i], at[i] - r);
            float d = hi - lo;
            if (d <= 0f) return 0f;
            share *= d / (r + r);
        }
        return share;
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera cam)
    {
        if (cam == null || mask == null) return;
        if (lighterAreas.Count == 0 && !frostInCave && (frostIn == null || frostIn.Length == 0)) return;
        (float a, float w, Color c) = Blended(cam.transform.position);
        Shader.SetGlobalFloat(Amount, a);
        Shader.SetGlobalFloat(Walls, w);
        Shader.SetGlobalColor(Colour, c);
        if (setter == null)
        {
            setter = new CommandBuffer();
            setter.name = "GillaSnowTex";
        }
        setter.Clear();
        setter.SetGlobalFloat(Amount, a);
        setter.SetGlobalFloat(Walls, w);
        setter.SetGlobalColor(Colour, c);
        context.ExecuteCommandBuffer(setter);
    }
}
