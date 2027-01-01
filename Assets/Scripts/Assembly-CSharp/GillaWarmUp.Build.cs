// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (IL2CPP ISIL), not the original source.
// This file: the copies of the LIV lens (with and without post) and of the mirror's camera, drawn for the
// warm-up's frames into targets made like theirs (LensCopies / Drawn), and the stand-ins for the members of
// MirrorSurface and GillaWaterSim the build calls that the project doesn't have yet.
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class GillaWarmUp
{
    private Camera[] lensCopies;
    private RenderTexture lensTarget;
    private RenderTexture lensLiv;
    private RenderTexture mirrorTarget;

    public static int LensFrames { get; private set; }
    public static int LensPostFrames { get; private set; }
    public static GraphicsFormat LensColour { get; private set; }
    public static GraphicsFormat LensDepth { get; private set; }
    public static int LensSamples { get; private set; }
    public static int LensResolves { get; private set; }
    public static int MirrorFrames { get; private set; }
    public static int MirrorSamples { get; private set; }
    public static GraphicsFormat MirrorColour { get; private set; }
    public static GraphicsFormat MirrorDepth { get; private set; }

    // Cameras like the LIV lens's (without and with post) and the mirror's, drawing the specks into targets
    // made like theirs, so their render passes are built too.
    private void LensCopies()
    {
        LensFrames = 0;
        LensPostFrames = 0;
        LensResolves = 0;
        MirrorFrames = 0;
        lensTarget = GillaLivLens.TargetLike(1280, 720, GillaLivLens.Samples);
        lensLiv = lensTarget.antiAliasing >= 2 ? GillaLivLens.TargetLike(1280, 720, 1) : null;
        LensSamples = lensTarget.antiAliasing;
        LensColour = lensTarget.graphicsFormat;
        LensDepth = lensTarget.depthStencilFormat;
        lensCopies = new Camera[3];
        for (int i = 0; i < 2; i++)
        {
            GameObject go = new GameObject(i == 0 ? "GillaWarmUpLens" : "GillaWarmUpLensPost");
            Camera cam = go.AddComponent<Camera>();
            cam.enabled = false;
            GillaLivLens.Configure(cam, i == 1);
            cam.targetTexture = lensTarget;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.02f;
            cam.cullingMask = -1;
            lensCopies[i] = cam;
        }
        mirrorTarget = new RenderTexture(64, 64, 24, RenderTextureFormat.Default);
        mirrorTarget.name = "GillaWarmUpMirror";
        mirrorTarget.antiAliasing = MirrorUsualSamples();   // the build: MirrorSurface.UsualSamples
        MirrorSamples = mirrorTarget.antiAliasing;
        MirrorColour = mirrorTarget.graphicsFormat;
        MirrorDepth = mirrorTarget.depthStencilFormat;
        GameObject mirrorGo = new GameObject("GillaWarmUpMirror");
        Camera mirror = mirrorGo.AddComponent<Camera>();
        mirror.enabled = false;
        mirror.stereoTargetEye = StereoTargetEyeMask.None;
        MirrorCheap(mirror);   // the build: MirrorSurface.Cheap(cam)
        mirror.targetTexture = mirrorTarget;
        mirror.fieldOfView = 60f;
        mirror.nearClipPlane = 0.02f;
        mirror.cullingMask = -1;
        lensCopies[2] = mirror;
        RenderPipelineManager.endCameraRendering += Drawn;
    }

    // Counts the copies' frames; a multisampled lens copy is resolved like LIV's.
    private void Drawn(ScriptableRenderContext context, Camera cam)
    {
        if (cam == lensCopies[0] || cam == lensCopies[1])
        {
            if (cam == lensCopies[0])
            {
                LensFrames++;
            }
            else
            {
                LensPostFrames++;
            }
            if (lensLiv != null)
            {
                GillaLivLens.Resolve(context, lensTarget, lensLiv);
                LensResolves++;
            }
        }
        else if (lensCopies.Length > 2 && cam == lensCopies[2])
        {
            MirrorFrames++;
        }
    }

    // ---- stand-ins for members the build has and the project doesn't yet ----

    // RECOVERY: stand-in for MirrorSurface.UsualSamples (not in the project's MirrorSurface yet): 2 on the older
    // headsets, else 4.
    private static int MirrorUsualSamples()
    {
        return MirrorOlder() ? 2 : 4;
    }

    // RECOVERY: stand-in for MirrorSurface.Older (not in the project's MirrorSurface yet): a Quest 2, or a
    // phone-class GPU like it (Adreno 650).
    private static bool MirrorOlder()
    {
        string device = (SystemInfo.deviceName + " " + SystemInfo.deviceModel).ToLowerInvariant();
        if (device.Contains("quest 2") || device.Contains("quest2"))
        {
            return true;
        }
        if (!Application.isMobilePlatform)
        {
            return false;
        }
        string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
        return gpu.Contains("adreno") && gpu.Contains("650");
    }

    // RECOVERY: stand-in for MirrorSurface.Cheap(cam) (not in the project's MirrorSurface yet): the mirror's
    // camera set up to draw as little as it can.
    private static void MirrorCheap(Camera cam)
    {
        cam.allowHDR = false;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.antialiasing = AntialiasingMode.None;
        data.allowXRRendering = false;
        data.stopNaN = false;
    }

}
