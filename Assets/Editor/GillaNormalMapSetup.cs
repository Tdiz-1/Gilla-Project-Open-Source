// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Keeps Android's normal map encoding on DXT5nm-style, as the original game had it.
// The normal maps here came out of the original's APK already packed that way (X in alpha, Y in red, green and blue),
// so they only read right with the DXT5nm-style decode. With Android on XYZ (Unity's default when the setting is
// empty), Android shaders read red, green and blue as X, Y and Z: Z then follows the texture's brightness, half the
// texels point into the surface, and every normal-mapped wall goes blotchy black and white under its lightmap, in the
// APK and in the editor while it's on the Android platform. Windows always decodes DXT5nm-style, so it never showed
// there. DXT5nm-style is also the better ASTC normal map layout on Quest (two channels instead of three).
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

[InitializeOnLoad]
public static class GillaNormalMapSetup
{
    static GillaNormalMapSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (!SessionState.GetBool("GillaNormalMapSetup", false))
            {
                SessionState.SetBool("GillaNormalMapSetup", true);
                Apply();
            }
        };
    }

    // Batch: -executeMethod GillaNormalMapSetup.Apply (normal maps reimport for Android when it's the active platform)
    public static void Apply()
    {
        if (PlayerSettings.GetNormalMapEncoding(NamedBuildTarget.Android) == NormalMapEncoding.DXT5nm)
        {
            return;
        }
        PlayerSettings.SetNormalMapEncoding(NamedBuildTarget.Android, NormalMapEncoding.DXT5nm);
        AssetDatabase.SaveAssets();
        Debug.Log("[GillaNormalMapSetup] Android normal map encoding set to DXT5nm-style (the original game's; the normal maps are packed that way)");
    }
}
