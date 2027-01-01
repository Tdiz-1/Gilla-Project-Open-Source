// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
// The headset's performance settings, made at start-up (not in the editor):
//  - older GPUs (an Adreno 650, the Quest 2 / Pro) draw at render scale 0.9 and full foveation; the rest
//    keep 1.0 and foveation 0.66 (applied at start and again 2 s later, once XR is up);
//  - on each scene with the base (Gilla_NewBase): baked lamps off, bloom off, the far clip at 150 m, the
//    staff room's door remembered (GillaAreas.ShutIn asks it what's shut in), the areas made, the
//    curtain down and the warm-up run;
//  - every frame, the far clip drops to 14 m while you're in the shut staff room (and back to 150 m),
//    unless something else set its own far clip.
// In the editor only the warm-up runs, on each scene with the base.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using Object = UnityEngine.Object;

public class GillaPerformance : MonoBehaviour
{
    private static GillaProximityDoor staffDoor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Application.isEditor)
        {
            SceneManager.sceneLoaded -= WarmUpHere;
            SceneManager.sceneLoaded += WarmUpHere;
            WarmUpHere(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            return;
        }
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        GameObject go = new GameObject("GillaPerformance");
        go.hideFlags = (HideFlags)61;
        Object.DontDestroyOnLoad(go);
        go.AddComponent<GillaPerformance>();
        UniversalRenderPipelineAsset asset = UniversalRenderPipeline.asset;
        if (OlderGpu() && asset != null)
        {
            asset.renderScale = 0.9f;
        }
        Debug.Log(string.Format("[GillaPerformance] {0}: foveation {1}, render scale {2}",
            SystemInfo.graphicsDeviceName, OlderGpu() ? 1f : 0.66f, asset != null ? asset.renderScale : 1f));
    }

    private static void WarmUpHere(Scene scene, LoadSceneMode mode)
    {
        if (GameObject.Find("Gilla_NewBase") == null) return;
        CurtainDown();
        GillaWarmUp.Run();
    }

    // The Quest 2 / Pro's Adreno 650.
    private static bool OlderGpu()
    {
        return (SystemInfo.graphicsDeviceName ?? "").Contains("650");
    }

    private static float FoveationHere()
    {
        return OlderGpu() ? 1f : 0.66f;
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    {
        GameObject baseObj = GameObject.Find("Gilla_NewBase");
        if (baseObj == null) return;
        BakedLampsOff();
        Volume[] volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.InstanceID);
        for (int i = 0; i < volumes.Length; i++)
        {
            Volume v = volumes[i];
            Bloom bloom;
            if (v.sharedProfile != null && v.sharedProfile.TryGet<Bloom>(out bloom))
            {
                bloom.active = false;
            }
        }
        Camera cam = Camera.main;
        if (cam != null) cam.farClipPlane = 150f;
        staffDoor = null;
        GillaProximityDoor[] doors = Object.FindObjectsByType<GillaProximityDoor>(FindObjectsSortMode.InstanceID);
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i].moderatorsOnly)
            {
                staffDoor = doors[i];
                break;
            }
        }
        SetAreasShutIn(StaffShutIn);
        GillaAreas.Make(baseObj.transform);
        CurtainDown();
        GillaWarmUp.Run();
    }

    public static int BakedLampsOff()
    {
        Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.InstanceID);
        int count = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            Light light = lights[i];
            if (!light.enabled) continue;
            if (!light.bakingOutput.isBaked) continue;
            if (light.bakingOutput.lightmapBakeType != LightmapBakeType.Baked) continue;
            light.enabled = false;
            count++;
        }
        return count;
    }

    private IEnumerator Start()
    {
        Apply();
        yield return new WaitForSeconds(2f);
        Apply();
    }

    // The staff room's box while its door is shut (GillaAreas hides what's outside it).
    private static Bounds? StaffShutIn(Vector3 eyes)
    {
        Bounds world;
        if (staffDoor != null && staffDoor.ShutAround(eyes, out world)) return world;
        return null;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        bool inside = staffDoor != null && staffDoor.isActiveAndEnabled && staffDoor.Shut
            && staffDoor.InStaffRoom(cam.transform.position);
        float want = inside ? 14f : 150f;
        float far = cam.farClipPlane;
        if (far == want) return;
        if (far != 150f && far != 14f) return;
        cam.farClipPlane = want;
    }

    private static void Apply()
    {
        List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        foreach (XRDisplaySubsystem display in displays)
        {
            display.foveatedRenderingFlags = (XRDisplaySubsystem.FoveatedRenderingFlags)0;
            display.foveatedRenderingLevel = OlderGpu() ? 1f : 0.66f;
        }
    }

    // ---- Stand-ins for members the build has that the project's other scripts don't yet (by name,
    // so they work once those scripts are rebuilt). RECOVERY: stand-in.

    // GillaCurtain.Down() (now rebuilt: a direct call).
    private static void CurtainDown()
    {
        GillaCurtain.Down();
    }

    // GillaAreas.ShutIn = f.
    private static void SetAreasShutIn(Func<Vector3, Bounds?> f)
    {
        GillaAreas.ShutIn = f;
    }
}
