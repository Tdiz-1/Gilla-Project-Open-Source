// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Quest refresh rate. A Quest app runs at 72 Hz unless it asks for more, and Unity has no setting for it, so this
// OpenXR feature asks the headset (XR_FB_display_refresh_rate) once the session starts: Quest 3 / 3S and newer get
// newerQuestHz; Quest 2, Quest Pro and the first Quest (Adreno 650 or older, the same split GillaPerformance's
// foveation uses) get quest2Hz. Only rates the headset lists are asked for (the nearest one
// at or under the setting); anything missing or failing just leaves the headset's own rate. The game has to hold the
// rate it asks for or the headset drops frames: 120 Hz means every frame in 8.3 ms, 90 Hz in 11.1 ms.
// Change the rates in Project Settings > XR Plug-in Management > OpenXR > Android > Gilla: Quest Refresh Rate (gear).
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

#if UNITY_EDITOR
[UnityEditor.XR.OpenXR.Features.OpenXRFeature(
    UiName = "Gilla: Quest Refresh Rate",
    BuildTargetGroups = new[] { UnityEditor.BuildTargetGroup.Android },
    Company = "Gilla",
    Desc = "Asks the Quest for a refresh rate (72 Hz by default, the shipped game's rate; Quest 3 / 3S can go to 80, 90 or 120).",
    OpenxrExtensionStrings = Extension,
    Version = "1.0.0",
    FeatureId = FeatureId)]
#endif
public class GillaRefreshRate : OpenXRFeature
{
    public const string FeatureId = "com.gilla.questrefreshrate";
    private const string Extension = "XR_FB_display_refresh_rate";

    [Tooltip("Hz on Quest 3, Quest 3S and newer: 72, 80, 90 or 120. 120 needs every frame in 8.3 ms.")]
    public float newerQuestHz = 72f;

    [Tooltip("Hz on Quest 2, Quest Pro and the first Quest (72 is their own rate).")]
    public float quest2Hz = 72f;

    /// <summary>The rate asked for this session (0: none), for a debug display.</summary>
    public static float Asked { get; private set; }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetInstanceProcAddrFn(ulong instance, [MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr function);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int EnumerateRatesFn(ulong session, uint capacity, out uint count, [Out] float[] rates);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int RequestRateFn(ulong session, float rate);

    private EnumerateRatesFn enumerateRates;
    private RequestRateFn requestRate;

    protected override bool OnInstanceCreate(ulong xrInstance)
    {
        enumerateRates = null;
        requestRate = null;
        try
        {
            if (!OpenXRRuntime.IsExtensionEnabled(Extension))
            {
                Debug.Log("[RefreshRate] the headset has no " + Extension + ": staying at its own rate");
                return true;
            }
            GetInstanceProcAddrFn getProc = Marshal.GetDelegateForFunctionPointer<GetInstanceProcAddrFn>(xrGetInstanceProcAddr);
            IntPtr fn;
            if (getProc(xrInstance, "xrEnumerateDisplayRefreshRatesFB", out fn) == 0 && fn != IntPtr.Zero)
            {
                enumerateRates = Marshal.GetDelegateForFunctionPointer<EnumerateRatesFn>(fn);
            }
            if (getProc(xrInstance, "xrRequestDisplayRefreshRateFB", out fn) == 0 && fn != IntPtr.Zero)
            {
                requestRate = Marshal.GetDelegateForFunctionPointer<RequestRateFn>(fn);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RefreshRate] couldn't load the refresh rate calls: " + e.Message);
            enumerateRates = null;
            requestRate = null;
        }
        return true;   // never stops the game starting
    }

    protected override void OnSessionBegin(ulong xrSession)
    {
        if (enumerateRates == null || requestRate == null) return;
        try
        {
            string device = SystemInfo.deviceModel + " / " + SystemInfo.graphicsDeviceName;
            bool quest2 = OlderGpu();
            float want = quest2 ? quest2Hz : newerQuestHz;
            uint count;
            if (enumerateRates(xrSession, 0, out count, null) != 0 || count == 0 || count > 64) return;
            float[] rates = new float[count];
            if (enumerateRates(xrSession, count, out count, rates) != 0) return;
            float pick = 0f;
            for (int i = 0; i < count && i < rates.Length; i++)
            {
                if (rates[i] <= want + 0.5f && rates[i] > pick) pick = rates[i];
            }
            if (pick <= 0f)
            {
                Debug.Log("[RefreshRate] " + device + ": no rate at or under " + want + " Hz (has " + string.Join(", ", rates) + ")");
                return;
            }
            int result = requestRate(xrSession, pick);
            if (result == 0) Asked = pick;
            Debug.Log("[RefreshRate] " + device + (quest2 ? " (Quest 2 class GPU)" : "") + ": asked for " + pick + " Hz of " + string.Join(", ", rates) + (result == 0 ? "" : " - refused, XrResult " + result));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[RefreshRate] couldn't set the refresh rate: " + e.Message);
        }
    }

    protected override void OnInstanceDestroy(ulong xrInstance)
    {
        enumerateRates = null;
        requestRate = null;
        Asked = 0f;
    }

    // Quest 1 (Adreno 540), Quest 2 and Quest Pro (Adreno 650); the Quest 3 / 3S have an Adreno 740.
    private static bool OlderGpu()
    {
        string gpu = SystemInfo.graphicsDeviceName;
        if (string.IsNullOrEmpty(gpu)) return false;
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(gpu, @"Adreno[^0-9]*([0-9]{3})");
        int model;
        return m.Success && int.TryParse(m.Groups[1].Value, out model) && model < 700;
    }
}
