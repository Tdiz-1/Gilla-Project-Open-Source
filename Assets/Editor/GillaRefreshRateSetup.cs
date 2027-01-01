// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Turns on the Gilla: Quest Refresh Rate OpenXR feature for Android (and only that).
// Menu: Gilla/XR/Turn On Quest Refresh Rate. Batch: -executeMethod GillaRefreshRateSetup.Run
// Once per machine (Dec 2026): Quest 3 from 90 Hz to 72 Hz, the shipped game's rate. Measured on a Quest 3: the
// shipped Gilla holds 72 steady (70-73 FPS, Sandbox full of monsters too); ours asked for 90 and got 41-77 in the
// base (Sandbox held 90), with the same GPU work a frame (6.1 vs 6.5 ms). Set it back in Project Settings > XR
// Plug-in Management > OpenXR > Android > Gilla: Quest Refresh Rate (gear) and it stays.
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;

[InitializeOnLoad]
public static class GillaRefreshRateSetup
{
    private const string OnceKey = "GillaRefreshRateSetup.72Hz";

    static GillaRefreshRateSetup()
    {
        EditorApplication.delayCall += MatchShippedRateOnce;
    }

    private static void MatchShippedRateOnce()
    {
        string key = OnceKey + "." + Application.dataPath;
        if (EditorPrefs.GetBool(key, false))
        {
            return;
        }
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        GillaRefreshRate feature = settings != null ? settings.GetFeature<GillaRefreshRate>() : null;
        if (feature == null)
        {
            return;   // not loaded yet / not in the settings: try again next load
        }
        EditorPrefs.SetBool(key, true);
        if (feature.newerQuestHz <= 72f)
        {
            return;
        }
        float was = feature.newerQuestHz;
        feature.newerQuestHz = 72f;
        EditorUtility.SetDirty(feature);
        AssetDatabase.SaveAssets();
        Debug.Log("[RefreshRate] Quest 3 / 3S: " + was + " Hz -> 72 Hz, the shipped game's rate (it holds it steady; ours dropped frames at 90 in the base). Change it in the Gilla: Quest Refresh Rate feature's settings.");
    }

    [MenuItem("Gilla/XR/Turn On Quest Refresh Rate")]
    public static void Run()
    {
        UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
        OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        GillaRefreshRate feature = settings != null ? settings.GetFeature<GillaRefreshRate>() : null;
        if (feature == null)
        {
            Debug.LogError("[RefreshRate] FAIL no OpenXR settings for Android, or the feature isn't in them");
            return;
        }
        feature.enabled = true;
        EditorUtility.SetDirty(feature);
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log("[RefreshRate] DONE on for Android: Quest 3 / 3S / Pro " + feature.newerQuestHz + " Hz, Quest 2 " + feature.quest2Hz + " Hz");
    }
}
