// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled IL2CPP build. Stamps Photon's app version with this build's number, as
// "b<code>", so players only ever meet players on the same build: Photon keeps different app versions apart,
// in rooms, lobbies and voice. Runs once before the first scene, before anything starts a runner
// (NetworkBootstrap) or a counting client (GillaOnline). In the editor it does nothing: the settings there
// are the asset itself.
// OPEN SOURCE: the shipped build read its number from a signed build stamp (Resources/GillaBuildStamp.json,
// written at build time with a signer hash); that stamp is gone, and the number is set here. Change Code
// when you make a new build that shouldn't share rooms with the old one.
using System;
using UnityEngine;
using Fusion.Photon.Realtime;

public static class GillaPhotonVersion
{
    // This build's number (v93).
    public const int Code = 515899;

    // The app version this build set ("" when it set none).
    public static string Current { get; private set; } = "";

    // This build's number. Shown on boards and sent with reports; nothing is checked against it.
    public static int BuildCode
    {
        get { return Code; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        Current = "";
        if (Application.isEditor) return;
        try
        {
            PhotonAppSettings settings = PhotonAppSettings.Global;
            if (settings == null || settings.AppSettings == null)
            {
                Debug.LogWarning("[GillaPhotonVersion] no Photon settings to set");
                return;
            }
            Current = "b" + Code.ToString();
            settings.AppSettings.AppVersion = Current;
            Debug.Log("[GillaPhotonVersion] Photon version " + Current + ": only this build's copies share its rooms, lobbies and voice");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaPhotonVersion] couldn't set Photon's version: " + e.Message);
        }
    }
}
