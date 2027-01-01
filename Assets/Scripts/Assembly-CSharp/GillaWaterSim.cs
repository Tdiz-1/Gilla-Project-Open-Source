// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (round 3).
// Splash waves: a 256 x 256 height field of 1/8 m cells round the camera (Hidden/Gilla/WaterSim), stepped
// 72 times a second while there's water near you to ring: a splash pool's (GillaSplashPool, its foam map
// holding its edges still), or with Cave set, that cave's water (GillaCaveWater.WaveArea: the box of
// water you're at, its edges held still by GillaCaveWater.OpenWater). Drops (Drop: splashes, strokes,
// drips) push dimples into it that ring out. Published as _GillaWaveTex / _GillaWaveRect for the water
// shaders (Gilla/DotWater, Gilla/CaveWater); the rect's zero while none runs. One runs at a time.
using System.Collections.Generic;
using UnityEngine;

public class GillaWaterSim : MonoBehaviour
{
    public Shader simShader;
    [Tooltip("A cave's water to ring (none: the splash pools').")]
    public GillaCaveWater cave;
    [Tooltip("How quick the waves spread (2 m/s or so at 0.22).")]
    public float spread = 0.22f;
    [Tooltip("How much of its speed and its height a wave keeps each step.")]
    public float damp = 0.993f;
    [Tooltip("How much of its speed and its height a wave keeps each step.")]
    public float keep = 0.9985f;
    public const int Size = 256;
    public const float Cell = 0.125f;
    private const float StepEvery = 1f / 72f;
    private const int MaxDrops = 8;
    private static GillaWaterSim running;
    private static readonly List<Vector4> pending = new List<Vector4>();
    private static readonly Vector4[] drops = new Vector4[8];
    private static readonly int WaveTex = Shader.PropertyToID("_GillaWaveTex");
    private static readonly int WaveRect = Shader.PropertyToID("_GillaWaveRect");
    private static readonly int SolidTex = Shader.PropertyToID("_SolidTex");
    private static readonly int SolidRect = Shader.PropertyToID("_SolidRect");
    private static readonly int SimRect = Shader.PropertyToID("_SimRect");
    private static readonly int Shift = Shader.PropertyToID("_Shift");
    private static readonly int C = Shader.PropertyToID("_C");
    private static readonly int Damp = Shader.PropertyToID("_Damp");
    private static readonly int Keep = Shader.PropertyToID("_Keep");
    private static readonly int DropCount = Shader.PropertyToID("_DropCount");
    private static readonly int Drops = Shader.PropertyToID("_Drops");
    private RenderTexture front;
    private RenderTexture back;
    private Material mat;
    private int cornerX;
    private int cornerZ;
    private bool placed;
    private bool broken;
    private float budget;

    // Some water's waves are being simulated (drops land).
    public static bool Running
    {
        get { return running != null; }
    }

    public static void Drop(Vector3 at, float strength)
    {
        if (running == null)
        {
            return;
        }
        if (pending.Count > 15)
        {
            pending.RemoveAt(0);
        }
        float s = Mathf.Clamp01(strength);
        pending.Add(new Vector4(at.x, at.z, Mathf.Lerp(0.25f, 0.8f, s), s * 0.57f + 0.18f));
    }

    private void OnDisable()
    {
        if (running == this)
        {
            Stop();
        }
    }

    // None runs (any more): its drops dropped and the water shaders told none runs.
    private void Stop()
    {
        running = null;
        pending.Clear();
        Shader.SetGlobalVector(WaveRect, Vector4.zero);
        placed = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        running = null;
        pending.Clear();
    }

    private void OnDestroy()
    {
        if (front != null)
        {
            front.Release();
        }
        if (back != null)
        {
            back.Release();
        }
        if (mat != null)
        {
            Destroy(mat);
        }
    }

    // The float format the waves are kept in (RGHalf, else ARGBHalf); false: neither renders here.
    private static bool Kind(out RenderTextureFormat format)
    {
        format = RenderTextureFormat.RGHalf;
        if (!SystemInfo.SupportsRenderTextureFormat(format))
        {
            format = RenderTextureFormat.ARGBHalf;
        }
        return SystemInfo.SupportsRenderTextureFormat(format);
    }

    // Loading (GillaWarmUp): the first sim's shader run once on two tiny targets, so the first splash
    // doesn't hitch compiling it.
    public static void WarmUp()
    {
        if (!Kind(out RenderTextureFormat format))
        {
            return;
        }
        GillaWaterSim sim = null;
        foreach (GillaWaterSim w in Object.FindObjectsByType<GillaWaterSim>(FindObjectsSortMode.InstanceID))
        {
            if (w != null && w.simShader != null)
            {
                sim = w;
                break;
            }
        }
        if (sim == null)
        {
            return;
        }
        RenderTexture prev = RenderTexture.active;
        RenderTexture a = RenderTexture.GetTemporary(4, 4, 0, format, RenderTextureReadWrite.Linear);
        RenderTexture b = RenderTexture.GetTemporary(4, 4, 0, format, RenderTextureReadWrite.Linear);
        Material m = new Material(sim.simShader);
        Graphics.Blit(a, b, m);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
        Destroy(m);
    }

    private bool Ready()
    {
        if (front != null)
        {
            return true;
        }
        if (broken || simShader == null)
        {
            return false;
        }
        if (!Kind(out RenderTextureFormat format))
        {
            broken = true;
            Debug.LogWarning("[GillaWaterSim] no float render textures here: the water stays still");
            return false;
        }
        front = Make("GillaWavesA", format);
        back = Make("GillaWavesB", format);
        mat = new Material(simShader);
        return true;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        Texture solid = null;
        Vector4 solidRect = Vector4.zero;
        if (cam != null)
        {
            if (cave != null)
            {
                if (cave.WaveArea(cam.transform.position, out Vector4 rect))
                {
                    solid = GillaCaveWater.OpenWater;
                    solidRect = rect;
                }
            }
            else
            {
                GillaSplashPool pool = GillaSplashPool.Near(cam.transform.position, 16f);
                if (pool != null && pool.FoamMap != null)
                {
                    solid = pool.FoamMap;
                    solidRect = pool.FoamRect;
                }
            }
        }
        // Nothing here to ring, or it can't run here.
        if (solid == null || !Ready())
        {
            if (running == this)
            {
                Stop();
            }
            return;
        }
        // Another one's running.
        if (running != null && running != this)
        {
            return;
        }
        if (running != this)
        {
            running = this;
            pending.Clear();
            placed = false;
        }
        Vector3 pos = cam.transform.position;
        int x = Mathf.RoundToInt(pos.x * 8f) - 128;
        int z = Mathf.RoundToInt(pos.z * 8f) - 128;
        if (!placed)
        {
            cornerX = x;
            cornerZ = z;
            placed = true;
        }
        budget = Mathf.Min(budget + Time.deltaTime, StepEvery * 2f);
        RenderTexture prev = RenderTexture.active;
        while (budget >= StepEvery)
        {
            budget -= StepEvery;
            Step(solid, solidRect, x, z);
        }
        RenderTexture.active = prev;
        Shader.SetGlobalTexture(WaveTex, front);
        // (corner x, corner z in metres, 1 / the area's size in metres (1/32), 1 while one runs), as the
        // build sets it and the water shaders (Gilla/CaveWater, Gilla/DotWater) read it.
        Shader.SetGlobalVector(WaveRect, new Vector4(cornerX * Cell, cornerZ * Cell, 1f / (Size * Cell), 1f));
    }

    private void Step(Texture solid, Vector4 solidRect, int x, int z)
    {
        mat.SetVector(Shift, new Vector4((x - cornerX) / 256f, (z - cornerZ) / 256f, 0f, 0f));
        cornerX = x;
        cornerZ = z;
        mat.SetVector(SimRect, new Vector4(x * Cell, z * Cell, Size * Cell, 0f));
        mat.SetTexture(SolidTex, solid);
        mat.SetVector(SolidRect, solidRect);
        mat.SetFloat(C, spread);
        mat.SetFloat(Damp, damp);
        mat.SetFloat(Keep, keep);
        int count = Mathf.Min(pending.Count, MaxDrops);
        for (int i = 0; i < count; i++)
        {
            drops[i] = pending[i];
        }
        pending.RemoveRange(0, count);
        mat.SetFloat(DropCount, count);
        mat.SetVectorArray(Drops, drops);
        Graphics.Blit(front, back, mat);
        RenderTexture t = front;
        front = back;
        back = t;
    }

    // A still 256 x 256 wave target (Ready's local Make in the build).
    internal static RenderTexture Make(string name, RenderTextureFormat format)
    {
        RenderTexture rt = new RenderTexture(256, 256, 0, format, RenderTextureReadWrite.Linear);
        rt.name = name;
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.useMipMap = false;
        rt.antiAliasing = 1;
        rt.Create();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(false, true, Color.clear);
        RenderTexture.active = prev;
        return rt;
    }
}
