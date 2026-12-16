// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Restored for the rebuilt project from the shipped build's metadata (no method bodies survived).
// The LIV camera's lens: a hidden Unity Camera that LIV (LCK 1.4.7) renders the video through. It is
// its own ILckCamera, registered with LIV's LckMediator, so LIV turns it on for the frames it wants
// and hands it the video's render texture; GillaLivCamera moves it every frame (selfie lens, your
// eyes, or behind you).
using System;
using Liv.Lck;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

public class GillaLivLens : MonoBehaviour, ILckCamera
{
    private static int made;
    private string id;
    private bool registered;

    public Camera Cam { get; private set; }

    public UniversalAdditionalCameraData Data { get; private set; }

    // The render texture LIV (or the camera's own preview) last gave the lens.
    public RenderTexture Target { get; private set; }

    public bool Registered { get { return registered; } }

    public virtual string CameraId
    {
        get
        {
            if (string.IsNullOrEmpty(id))
            {
                id = "GillaLivLens" + made.ToString();
            }
            return id;
        }
    }

    // A lens of its own (not under the camera's body: GillaLivCamera places it every frame).
    public static GillaLivLens Make()
    {
        made++;
        GameObject go = new GameObject("GillaLivLens");
        go.SetActive(false);
        Camera cam = go.AddComponent<Camera>();
        cam.enabled = false;
        GillaLivLens lens = go.AddComponent<GillaLivLens>();
        lens.Cam = cam;
        bool post = true;
        Camera eyes = Camera.main;
        if (eyes != null)
        {
            UniversalAdditionalCameraData eyesData;
            if (eyes.TryGetComponent(out eyesData))
            {
                post = eyesData.renderPostProcessing;
            }
            cam.depth = eyes.depth - 5f;
            cam.backgroundColor = eyes.backgroundColor;
            cam.clearFlags = eyes.clearFlags;
        }
        lens.Data = Configure(cam, post);
        go.SetActive(true);
        try
        {
            LckMediator.RegisterCamera(lens);
            lens.registered = true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaLivLens] LIV didn't take the lens: " + e.Message);
        }
        return lens;
    }

    // A camera made to film for LIV: never drawn to the headset, its own picture only.
    public static UniversalAdditionalCameraData Configure(Camera cam, bool post)
    {
        if (cam == null) return null;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 600f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.useOcclusionCulling = true;
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.allowXRRendering = false;
            data.renderPostProcessing = post;
            data.renderShadows = true;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.UsePipelineSettings;
            data.requiresDepthOption = CameraOverrideOption.UsePipelineSettings;
        }
        return data;
    }

    // A target like LIV's own (sRGB colour, depth with stencil): for the preview without LIV.
    public static RenderTexture TargetLike(int width, int height)
    {
        RenderTextureDescriptor d = new RenderTextureDescriptor(Mathf.Max(16, width), Mathf.Max(16, height),
            GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.D24_UNorm_S8_UInt)
        {
            useMipMap = false,
            msaaSamples = 1,
            sRGB = true
        };
        RenderTexture rt = new RenderTexture(d);
        rt.name = "GillaLivLens";
        rt.filterMode = FilterMode.Bilinear;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.Create();
        return rt;
    }

    private void OnDestroy()
    {
        if (!registered) return;
        registered = false;
        try { LckMediator.UnregisterCamera(this); }
        catch (Exception) { }
    }

    public virtual void ActivateCamera(RenderTexture renderTexture)
    {
        if (Cam == null) return;
        Target = renderTexture;
        Cam.targetTexture = renderTexture;
        Cam.enabled = renderTexture != null;
    }

    public virtual void DeactivateCamera()
    {
        if (Cam == null) return;
        Cam.enabled = false;
        Cam.targetTexture = null;
    }

    public virtual Camera GetCameraComponent()
    {
        return Cam;
    }
}
