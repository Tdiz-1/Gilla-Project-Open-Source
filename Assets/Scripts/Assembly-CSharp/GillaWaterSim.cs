// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source); the newer build's cave added.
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
        Stop();
    }

    // This one's not running (any more): its drops dropped and the water shaders told none runs.
    private void Stop()
    {
        placed = false;
        if (running != this)
        {
            return;
        }
        running = null;
        pending.Clear();
        Shader.SetGlobalVector(WaveRect, Vector4.zero);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget()
    {
        running = null;
        pending.Clear();
    }

    private void OnDestroy()
    {
        Stop();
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

    private bool Ready()
    {
        if (front != null)
        {
            return true;
        }
        if (broken)
        {
            return false;
        }
        Shader shader = simShader != null ? simShader : Shader.Find("Hidden/Gilla/WaterSim");
        if (shader == null)
        {
            broken = true;
            Debug.LogWarning("[GillaWaterSim] no sim shader: the water stays still");
            return false;
        }
        RenderTextureFormat format = RenderTextureFormat.RGHalf;
        if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf))
        {
            format = RenderTextureFormat.ARGBHalf;
        }
        if (SystemInfo.SupportsRenderTextureFormat(format))
        {
            front = Make("GillaWavesA", format);
            back = Make("GillaWavesB", format);
            mat = new Material(shader);
            return true;
        }
        broken = true;
        Debug.LogWarning("[GillaWaterSim] no float render textures here: the water stays still");
        return false;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        Texture solid = null;
        Vector4 solidRect = Vector4.zero;
        if (cam != null)
        {
            Vector3 eye = cam.transform.position;
            if (cave != null)
            {
                Vector4 rect;
                if (cave.isActiveAndEnabled && cave.WaveArea(eye, out rect))
                {
                    solid = GillaCaveWater.OpenWater;
                    solidRect = rect;
                }
            }
            else
            {
                GillaSplashPool pool = GillaSplashPool.Near(eye, 16f);
                if (pool != null && pool.FoamMap != null)
                {
                    solid = pool.FoamMap;
                    solidRect = pool.FoamRect;
                }
            }
        }
        // Nothing here to ring, another one's running, or it can't run here.
        if (solid == null || (running != null && running != this) || !Ready())
        {
            Stop();
            return;
        }
        running = this;
        Vector3 pos = cam.transform.position;
        int cx = Mathf.RoundToInt(pos.x * 8f);
        int cz = Mathf.RoundToInt(pos.z * 8f);
        RenderTexture prev = RenderTexture.active;
        if (!placed)
        {
            // (Re)started: still water where it starts, not the last water's waves.
            cornerX = cx - 128;
            cornerZ = cz - 128;
            placed = true;
            Clear(front);
            Clear(back);
        }
        budget = Mathf.Min(budget + Time.deltaTime, StepEvery * 2f);
        while (budget >= StepEvery)
        {
            budget -= StepEvery;
            Step(solid, solidRect, cx - 128, cz - 128);
        }
        RenderTexture.active = prev;
        Shader.SetGlobalTexture(WaveTex, front);
        Shader.SetGlobalVector(WaveRect, new Vector4(cornerX, cornerZ, 0f, 0f));
    }

    private void Step(Texture solid, Vector4 solidRect, int x, int z)
    {
        mat.SetVector(Shift, new Vector4((x - cornerX) / 256f, (z - cornerZ) / 256f, 0f, 0f));
        cornerX = x;
        cornerZ = z;
        mat.SetVector(SimRect, new Vector4(x / 8f, z / 8f, 32f, 0f));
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

    private static void Clear(RenderTexture rt)
    {
        if (rt == null) return;
        RenderTexture.active = rt;
        GL.Clear(false, true, new Color(0f, 0f, 0f, 0f));
    }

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
        GL.Clear(false, true, new Color(0f, 0f, 0f, 0f));
        RenderTexture.active = prev;
        return rt;
    }
}
