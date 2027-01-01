// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// The LIV camera's lens: a hidden Unity Camera that LIV (LCK) renders the video through. It is its own
// ILckCamera, registered with LIV's LckMediator under the id "GillaLivLens", so LIV turns it on for the
// frames it wants and hands it the video's render texture; GillaLivCamera moves it every frame.
// When the headset can afford it (Vulkan / D3D11: 4x MSAA, 2x on an Adreno 650), the lens draws into a
// multisampled texture of its own and resolves it into LIV's texture after each of its frames. That
// texture is freed FreeAfter seconds after LIV last turned the lens on.
using Liv.Lck;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class GillaLivLens : MonoBehaviour, ILckCamera
{
    private static int samples;
    public static float FreeAfter = 5f;

    private RenderTexture drawing;
    private RenderTexture liv;
    private float lastOn;

    public Camera Cam { get; private set; }

    public UniversalAdditionalCameraData Data { get; private set; }

    public string CameraId { get { return "GillaLivLens"; } }

    // The MSAA samples the lens draws with (picked once for this headset).
    public static int Samples
    {
        get
        {
            if (samples <= 0) samples = PickSamples();
            return samples;
        }
    }

    public static void SamplesForTest(int n)
    {
        samples = n;
    }

    private static int PickSamples()
    {
        GraphicsDeviceType type = SystemInfo.graphicsDeviceType;
        if (type != GraphicsDeviceType.Vulkan && type != GraphicsDeviceType.Direct3D11) return 1;
        string name = SystemInfo.graphicsDeviceName ?? "";
        int want = name.Contains("650") ? 2 : 4;
        RenderTextureDescriptor d = Descriptor(1280, 720, want);
        int can = SystemInfo.GetRenderTextureSupportedMSAASampleCount(d);
        int n = want < can ? want : can;
        return n > 1 ? n : 1;
    }

    // How many times a multisampled frame was resolved into LIV's texture.
    public static int Resolves { get; private set; }

    public bool HasOwnTexture { get { return drawing != null; } }

    // A lens of its own (not under the camera's body: GillaLivCamera places it every frame).
    public static GillaLivLens Make()
    {
        GameObject go = new GameObject("GillaLivLens");
        Camera cam = go.AddComponent<Camera>();
        cam.enabled = false;
        GillaLivLens lens = go.AddComponent<GillaLivLens>();
        lens.Cam = cam;
        lens.Data = Configure(cam, false);
        LckMediator.RegisterCamera(lens);
        return lens;
    }

    // A camera made to film for LIV: never drawn to the headset.
    public static UniversalAdditionalCameraData Configure(Camera cam, bool post)
    {
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.allowMSAA = Samples > 1;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.allowXRRendering = false;
        data.renderPostProcessing = post;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.requiresColorOption = CameraOverrideOption.Off;
        return data;
    }

    // A target like LIV's own (sRGB colour, depth with stencil): for the preview without LIV.
    public static RenderTexture TargetLike(int width, int height, int samples = 1)
    {
        if (samples >= 2)
        {
            return Multisampled(Descriptor(width, height, 1), samples, "GillaLivLensLikeSamples");
        }
        RenderTexture rt = new RenderTexture(Descriptor(width, height, 1));
        rt.antiAliasing = 1;
        rt.filterMode = FilterMode.Point;
        rt.name = "GillaLivLensLike";
        rt.Create();
        return rt;
    }

    private static RenderTextureDescriptor Descriptor(int width, int height, int samples)
    {
        RenderTextureDescriptor d = new RenderTextureDescriptor(width, height, GraphicsFormat.R8G8B8A8_SRGB,
            GraphicsFormat.D24_UNorm_S8_UInt);
        d.useMipMap = false;
        d.msaaSamples = samples;
        d.sRGB = true;
        return d;
    }

    private static RenderTexture Multisampled(RenderTextureDescriptor like, int samples, string name)
    {
        like.msaaSamples = samples;
        like.bindMS = false;
        like.memoryless = RenderTextureMemoryless.None;
        like.useMipMap = false;
        like.autoGenerateMips = false;
        RenderTexture rt = new RenderTexture(like);
        rt.filterMode = FilterMode.Point;
        rt.name = name;
        rt.hideFlags = HideFlags.DontSave;
        rt.Create();
        return rt;
    }

    // The texture the lens draws into for LIV's texture `to`: its own multisampled one (kept while it
    // still matches), or `to` itself when the headset draws without MSAA.
    private RenderTexture DrawInto(RenderTexture to)
    {
        if (Samples <= 1)
        {
            Free();
            return to;
        }
        if (drawing != null && drawing.IsCreated())
        {
            if (drawing.width == to.width && drawing.height == to.height && drawing.antiAliasing == Samples
                && drawing.graphicsFormat == to.graphicsFormat && drawing.depthStencilFormat == to.depthStencilFormat)
            {
                return drawing;
            }
        }
        Free();
        drawing = Multisampled(to.descriptor, Samples, "GillaLivLensSamples");
        return drawing;
    }

    public static void Resolve(ScriptableRenderContext context, RenderTexture from, RenderTexture to)
    {
        CommandBuffer cmd = CommandBufferPool.Get("GillaLivLens resolve");
        cmd.Blit(from, (RenderTargetIdentifier)to);
        context.ExecuteCommandBuffer(cmd);
        CommandBufferPool.Release(cmd);
        context.Submit();
    }

    private void OnEnable()
    {
        RenderPipelineManager.endCameraRendering += Drawn;
    }

    private void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= Drawn;
    }

    // After the lens drew into its own texture: resolve it into LIV's.
    private void Drawn(ScriptableRenderContext context, Camera c)
    {
        if (c == null || c != Cam) return;
        if (drawing == null || liv == null) return;
        if (c.targetTexture != drawing) return;
        Resolve(context, drawing, liv);
        Resolves++;
    }

    private void Update()
    {
        if (drawing == null) return;
        if (Cam != null && Cam.enabled) return;
        if (Time.unscaledTime - lastOn <= FreeAfter) return;
        Free();
    }

    private void Free()
    {
        if (drawing == null) return;
        if (Cam != null && Cam.targetTexture == drawing) Cam.targetTexture = null;
        drawing.Release();
        Destroy(drawing);
        drawing = null;
    }

    private void OnDestroy()
    {
        Free();
        if (LckMediator.GetCameraById("GillaLivLens") != (ILckCamera)this) return;
        LckMediator.UnregisterCamera(this);
    }

    public void ActivateCamera(RenderTexture renderTexture)
    {
        if (Cam == null) return;
        liv = renderTexture;
        lastOn = Time.unscaledTime;
        Cam.targetTexture = renderTexture != null ? DrawInto(renderTexture) : null;
        Cam.enabled = renderTexture != null;
    }

    public void DeactivateCamera()
    {
        if (Cam == null) return;
        Cam.enabled = false;
        Cam.targetTexture = null;
    }

    public Camera GetCameraComponent()
    {
        return Cam;
    }
}
