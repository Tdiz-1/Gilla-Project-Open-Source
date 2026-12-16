// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed from the IL2CPP build (decompiled, not the original source).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

public class GillaPerformance : MonoBehaviour
{
    private const float Foveation = 0.66f;
    private const float FarClip = 150f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isEditor)
        {
            return;
        }
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        GameObject go = new GameObject("GillaPerformance");
        go.hideFlags = (HideFlags)0x3d;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaPerformance>();
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        GameObject baseObj = GameObject.Find("Gilla_NewBase");
        if (baseObj == null)
        {
            return;
        }
        BakedLampsOff();
        Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.InstanceID);
        for (int i = 0; i < volumes.Length; i++)
        {
            Volume volume = volumes[i];
            if (volume.sharedProfile != null)
            {
                Bloom bloom;
                if (volume.sharedProfile.TryGet<Bloom>(out bloom))
                {
                    bloom.active = false;
                }
            }
        }
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.farClipPlane = FarClip;
        }
        GillaAreas.Make(baseObj.transform);
        GillaWarmUp.Run();
    }

    public static int BakedLampsOff()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID);
        int count = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            Light light = lights[i];
            if (light.enabled && light.bakingOutput.isBaked && light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked)
            {
                light.enabled = false;
                count++;
            }
        }
        return count;
    }

    private IEnumerator Start()
    {
        Apply();
        yield return new WaitForSeconds(2f);
        Apply();
    }

    private static void Apply()
    {
        float level = FoveationHere();
        List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems<XRDisplaySubsystem>(displays);
        foreach (XRDisplaySubsystem display in displays)
        {
            display.foveatedRenderingFlags = (XRDisplaySubsystem.FoveatedRenderingFlags)0;
            display.foveatedRenderingLevel = level;
        }
    }

    // The older headsets' GPUs (Quest 1's Adreno 540, Quest 2 / Pro's Adreno 650) need the edges cheaper:
    // full foveation there; the Quest 3 / 3S (Adreno 740) keep the lighter level.
    private const float OlderFoveation = 1f;

    private static bool OlderGpu()
    {
        string gpu = SystemInfo.graphicsDeviceName;
        if (string.IsNullOrEmpty(gpu)) return false;
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(gpu, @"Adreno[^0-9]*([0-9]{3})");
        int model;
        return m.Success && int.TryParse(m.Groups[1].Value, out model) && model < 700;
    }

    private static float FoveationHere()
    {
        return OlderGpu() ? OlderFoveation : Foveation;
    }
}
