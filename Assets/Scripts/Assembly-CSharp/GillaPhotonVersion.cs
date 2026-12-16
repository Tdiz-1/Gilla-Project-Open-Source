// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Stamps Photon's app version with this build's number (Resources/GillaBuildStamp.json, "code"), so
// players only ever meet players on the same build: Photon keeps different app versions apart, in
// rooms, lobbies and the player counts alike. Runs once before the first scene, before anything
// starts a runner (NetworkBootstrap) or a counting client (GillaOnline), both of which copy
// PhotonAppSettings.Global.
using System;
using System.Globalization;
using UnityEngine;
using Fusion.Photon.Realtime;

public static class GillaPhotonVersion
{
    private const string StampName = "GillaBuildStamp";

    public static string Current { get; private set; } = "";

    [Serializable]
    private class Stamp
    {
        public int code;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        Current = "";
        try
        {
            PhotonAppSettings settings = PhotonAppSettings.Global;
            if (settings == null || settings.AppSettings == null)
            {
                Debug.LogWarning("[GillaPhotonVersion] no PhotonAppSettings in Resources: left as it is");
                return;
            }
            FusionAppSettings app = settings.AppSettings;
            if (!string.IsNullOrEmpty(app.AppVersion))
            {
                // Someone set one on purpose (the settings asset): theirs stands.
                Current = app.AppVersion;
                return;
            }
            int code = 0;
            TextAsset asset = Resources.Load<TextAsset>(StampName);
            if (asset != null)
            {
                Stamp stamp = JsonUtility.FromJson<Stamp>(asset.text);
                if (stamp != null) code = stamp.code;
            }
            string version = code > 0 ? code.ToString(CultureInfo.InvariantCulture) : Application.version;
            if (string.IsNullOrEmpty(version)) return;
            app.AppVersion = version;
            Current = version;
#if UNITY_EDITOR
            // In the editor the settings are the asset itself: put it back when play stops, so the
            // stamp never ends up saved into PhotonAppSettings.asset.
            UnityEditor.EditorApplication.playModeStateChanged += PutBack;
#endif
            Debug.Log("[GillaPhotonVersion] Photon app version " + version);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GillaPhotonVersion] couldn't set the Photon app version: " + e.Message);
        }
    }

#if UNITY_EDITOR
    private static void PutBack(UnityEditor.PlayModeStateChange change)
    {
        if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
        UnityEditor.EditorApplication.playModeStateChanged -= PutBack;
        PhotonAppSettings settings = PhotonAppSettings.Global;
        if (settings != null && settings.AppSettings != null && settings.AppSettings.AppVersion == Current)
        {
            settings.AppSettings.AppVersion = "";
        }
        Current = "";
    }
#endif
}
